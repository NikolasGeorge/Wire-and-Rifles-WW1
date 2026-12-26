using System;

// The Support's trench mortar. As in Arma (the user's wish, in place of Battlefield 1's): he lays it by
// bearing and elevation and reads off a table how far that throws; nothing shows him where a bomb will
// come down. Pure numbers and the path of the bomb, unit-tested. The path is a true arc with the
// earth's own gravity: the shorter the shot, the steeper the tube and the longer the flight.
// FortificationManager.Mortar.cs is the server's side, MortarCrew his own, MortarGun the look.
public static class MortarRules
{
    // ---- Its bombs ----

    // One, and then ten seconds till the next (the user, 26 December 2026; it was five, 2 s apart, and 8 for all of them).
    public const int Bombs = 1;
    public const float RefillSeconds = 10f; // after the last shot he has all of them again
    public const float LoadSeconds = 2f;    // from one to the next, if he ever has more again
    public const float LostSeconds = 45f;   // one that was destroyed: till the next has bombs

    // How many he has now, so long after his last shot.
    public static int BombsAt(int left, float sinceShot, float refill = RefillSeconds) => sinceShot >= refill ? Bombs : Math.Max(0, left);

    // People: this near it kills outright, then it falls off to nothing at BlastRadius. The
    // Officer's mortar strike does 160 over 8 m, a frag grenade 90 over 14.
    public const float DirectHit = 1.5f;
    public const float BlastRadius = 7f;
    public const float MaxDamage = 110f;
    public const float StructureRadius = 4f;
    public const float StructureDamage = 1200f; // a trench wall has 6000: five on one spot
    public const float CraterScale = 1f;        // a grenade 1.2
    public const string KillLabel = "Trench mortar";

    public const float Health = 300f; // of the mortar itself
    public const float SetUpWait = 1f;

    // ---- Its weight, and a second man at it ----
    // Hard to turn alone (the user's wish); a mate who helps takes 55% off its loading and turns it quicker.
    // So one with two men throws more than two with one each (his wish too): their refill is quicker as well.

    public const float HelpSaves = 0.55f;
    public const float TurnAlone = 4f, TurnHelped = 12f; // degrees a second
    public const float SettleSeconds = 4f; // set down: till it is firm enough to fire, or that would be the quick way to turn it

    public static float LoadTime(bool helped) => helped ? LoadSeconds * (1f - HelpSaves) : LoadSeconds;
    public static float RefillTime(bool helped) => helped ? RefillSeconds * (1f - HelpSaves) : RefillSeconds;
    public static float TurnSpeed(bool helped) => helped ? TurnHelped : TurnAlone;

    // ---- What the man it killed learns of it ----

    public const float MarkSeconds = 8f; // on his deploy map, from when he first sees that
    public const float MarkFades = 1.5f; // of them
    public const float MarkWaits = 20f;  // for the map to come up at all

    // How much there is to see of the mark so long after he first saw it.
    public static float Mark(float shownFor) => Math.Max(0f, Math.Min(1f, (MarkSeconds - shownFor) / MarkFades));

    // An enemy's mortar gives itself away with a kill, nobody's own does.
    public static bool GivesItselfAway(string method, Team gunner, Team victim) =>
        method == KillLabel && gunner != Team.Neutral && gunner != victim;

    // ---- Where it reaches ----

    public const float MinRange = 40f;
    public const float MaxRange = 200f; // from one's own trench to the bridge and past it, not to the enemy's trench
    public const float Traverse = 40f; // degrees to either side of the way he set it down
    public const float TooNear = 9f;   // a bomb that would burst nearer than this to it is not fired

    public const float Gravity = 9.81f; // 6.4 seconds in the air to 200 m, 9 to 40 m
    public static readonly float Speed = (float)Math.Sqrt(Gravity * MaxRange);

    // How far up the tube is tipped to throw it so far over level ground: 45 degrees at the most.
    public static float Elevation(float range)
    {
        double share = Math.Max(0.0, Math.Min(1.0, range / MaxRange));
        return (float)(90.0 - Math.Asin(share) * 90.0 / Math.PI);
    }

    // The other way round: how far that throws it.
    public static float RangeOf(float elevation) =>
        Math.Max(MinRange, Math.Min(MaxRange, (float)(MaxRange * Math.Sin(2.0 * elevation * Math.PI / 180.0))));

    // His two wheels go in notches; the table is printed in them too, so that each line can be laid.
    public const float LeastElevation = 45f;
    public const float MostElevation = 84.25f;
    public const float ElevationStep = 0.25f; // 2 metres and less
    public const float BearingStep = 0.5f;    // 1.7 metres at the most
    public const float TableFrom = MinRange;
    public const float TableStep = 10f;

    public static float OnTheDial(float value, float step) => (float)(Math.Round(value / (double)step) * step);

    // The bomb so long after the shot: metres ahead of the muzzle and above it.
    public static void At(float range, float seconds, out float ahead, out float up)
    {
        double angle = Elevation(range) * Math.PI / 180.0;
        ahead = (float)(Speed * Math.Cos(angle) * seconds);
        up = (float)(Speed * Math.Sin(angle) * seconds - 0.5 * Gravity * seconds * seconds);
    }

    // Down again at the height it was fired from.
    public static float Flight(float range) => (float)(2.0 * Speed * Math.Sin(Elevation(range) * Math.PI / 180.0) / Gravity);

    // ---- How true it shoots ----
    // The same every time, or nobody could correct it: what is off is how it was laid.

    public static float Spread(float metres) => 1f + 0.01f * Math.Max(0f, metres);

    // ---- Against mortar calculators, at no cost to a crew that watches ----
    // Every mortar throws a few metres off, each time it is set down in a way of its own, and
    // differently for targets far from each other; the player is never told. Close to a target it is
    // all but the same, so the one bomb that a crew needs for the wind anyway shows them both, and they
    // correct them together. One who only trusts his sums is off at every new target.

    public const float QuirkMost = 9f;   // metres
    public const float QuirkEvery = 80f; // metres from one target to where it is quite another

    // right, ahead: where it is laid for, as it was set down. Added to that.
    public static void Quirk(int seed, float right, float ahead, out float x, out float z)
    {
        int column = (int)Math.Floor(right / QuirkEvery), row = (int)Math.Floor(ahead / QuirkEvery);
        float u = right / QuirkEvery - column, v = ahead / QuirkEvery - row;
        u = u * u * (3f - 2f * u);
        v = v * v * (3f - 2f * v);
        x = z = 0f;

        for (int i = 0; i < 2; i++)
        for (int j = 0; j < 2; j++)
        {
            float share = (i == 1 ? u : 1f - u) * (j == 1 ? v : 1f - v);
            double way = Dice(seed, column + i, row + j, 1) * 2.0 * Math.PI;
            float far = QuirkMost * (0.6f + 0.4f * Dice(seed, column + i, row + j, 2));
            x += share * far * (float)Math.Cos(way);
            z += share * far * (float)Math.Sin(way);
        }
    }

    // ---- Spotters ----
    // The user's rule: a bomb laid on a marked spot is 50% truer, on one that two have marked it is pin point.

    public const float SpotSeconds = 40f;  // a mark stands, or till its man is dead
    public const float SpotFar = 450f;     // he may be from it
    public const float SpotReach = 8f;     // it is laid on a mark, or would land there: all that the mark gives
    public const float SpotFades = 20f;    // less and less of it to here
    public const float SpotTogether = 10f; // two marks are of one spot

    // How much of what it is off is gone: it lands so much of the way from there to the mark.
    // off: metres from the mark that it is laid.
    public static float SpotShare(int spotters, float off = 0f) =>
        Math.Max(0f, Math.Min(1f, 0.5f * spotters)) * Math.Max(0f, Math.Min(1f, (SpotFades - off) / (SpotFades - SpotReach)));

    // "Having spotters removes the need to do any math" (the user): one key lays it on what they marked.
    // right, ahead: from it, the way it was set down. The turn and the elevation for that, in whole notches;
    // what it says if it cannot be laid there, else null.
    public static string LayOn(float right, float ahead, out float turn, out float up)
    {
        float range = (float)Math.Sqrt(right * right + ahead * ahead);
        turn = OnTheDial((float)(Math.Atan2(right, ahead) * 180.0 / Math.PI), BearingStep);
        up = OnTheDial(Elevation(range), ElevationStep);
        return range < MinRange ? "THE MARK IS TOO NEAR" : range > MaxRange ? "THE MARK IS TOO FAR AWAY"
            : Math.Abs(turn) > Traverse ? "THE MARK IS TOO FAR ROUND: SET IT DOWN FACING IT" : null;
    }

    // Its sights are its own too: both dials begin somewhere else on every one of them. His map measures
    // on the same dial and his table is printed for it, so to him they are always right; the direction
    // and the angle that a page on the internet works out from two spots on a map are not.
    // turn: added to the compass, whole notches all the way round; tube: added to the elevation, never next to nothing.
    public const float TubeLeast = 3f, TubeMost = 12f;

    public static void Sights(int seed, out float turn, out float tube)
    {
        turn = OnTheDial(Dice(seed, 0, 0, 3) * 360f, BearingStep);
        float off = TubeLeast + (TubeMost - TubeLeast) * Dice(seed, 0, 0, 4);
        tube = OnTheDial(Dice(seed, 0, 0, 5) < 0.5f ? -off : off, ElevationStep);
    }

    private static float Dice(int seed, int x, int y, int which)
    {
        unchecked
        {
            int h = seed * 374761393 + x * 668265263 + y * 2147483647 + which * 1274126177;
            h = (h ^ (int)((uint)h >> 13)) * 1274126177;
            h ^= (int)((uint)h >> 16);
            return (uint)h / 4294967296f;
        }
    }

    // The mark, metres to the right of the mortar and ahead of it as it was set down, kept
    // within what it reaches.
    public static void Hold(ref float right, ref float ahead)
    {
        float range = (float)Math.Sqrt(right * right + ahead * ahead);
        double turn = range < 0.01f ? 0.0 : Math.Atan2(right, ahead);
        double most = Traverse * Math.PI / 180.0;
        turn = Math.Max(-most, Math.Min(most, turn));
        range = Math.Max(MinRange, Math.Min(MaxRange, range));
        right = (float)(Math.Sin(turn) * range);
        ahead = (float)(Math.Cos(turn) * range);
    }

}
