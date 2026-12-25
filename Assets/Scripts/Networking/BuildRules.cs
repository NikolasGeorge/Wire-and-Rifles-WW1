using System;

// Arithmetic of the buildable structures, with no Unity dependency so the test
// project compiles this file directly. All of it is in a piece's own axes: x
// across, y up, z along, in metres. FortificationManager and
// FortificationBuilder share it, so the blueprint and what is built agree.
public static class BuildRules
{
    // Two sheets of iron side by side overlap by this much: no daylight.
    public const float SheetOverlap = 0.07f;

    // A piece snaps on to one of its kind no further off than this from its edge.
    public const float SnapReach = 1.25f;

    // A man's feet are this far from the ladder's middle, across and off it, and
    // he still holds on.
    public const float LadderReachAcross = 0.3f;
    public const float LadderReachOff = 0.7f;

    // Where the next piece goes, seen from the one it is put beside: exactly one
    // piece along x or along z, on the side that is looked at. Looked at on the
    // piece itself, the nearest of its four sides.
    public static void Snap(float atX, float atZ, float lowX, float highX, float lowZ, float highZ, float overlap,
        out float moveX, out float moveZ)
    {
        float sizeX = Math.Max(0.1f, highX - lowX), sizeZ = Math.Max(0.1f, highZ - lowZ);

        // -0.5 to 0.5 within the piece, more outside.
        float x = (atX - (lowX + highX) * 0.5f) / sizeX, z = (atZ - (lowZ + highZ) * 0.5f) / sizeZ;

        // Off a side, by how much in metres; on the piece, the nearest side.
        float offX = (Math.Abs(x) - 0.5f) * sizeX, offZ = (Math.Abs(z) - 0.5f) * sizeZ;
        bool alongX = offX >= offZ;
        moveX = alongX ? (x < 0f ? -1f : 1f) * (sizeX - overlap) : 0f;
        moveZ = alongX ? 0f : (z < 0f ? -1f : 1f) * (sizeZ - overlap);
    }

    // A stretch of wall, wire, duckboards: the next piece's near end goes on the
    // end of the one that stands there, at whatever angle it is turned to, so a
    // line can turn a corner. All flat (x and z). at: where he aims; joint: the
    // end it is put on; wayX/wayZ: along the new piece; half: from its middle to
    // its own joint. True if that leaves it within SnapReach of where he aims.
    public static bool JoinEnd(float atX, float atZ, float jointX, float jointZ, float wayX, float wayZ, float half,
        out float x, out float z, out float off, float reach = SnapReach)
    {
        float side = (atX - jointX) * wayX + (atZ - jointZ) * wayZ < 0f ? -1f : 1f;
        x = jointX + wayX * side * half;
        z = jointZ + wayZ * side * half;
        off = (float)Math.Sqrt((atX - x) * (atX - x) + (atZ - z) * (atZ - z));
        return off < reach;
    }

    // A fire step goes with its back to the wall he looks at. at: where he aims,
    // seen from the wall (x along it, z off it); half: the wall's own half
    // length; reach: how far off it he may aim.
    public static bool BacksOn(float atX, float atZ, float half, float reach)
    {
        return Math.Abs(atX) <= half + 0.2f && Math.Abs(atZ) <= reach;
    }

    // From a point to the nearest bit of a box; 0 inside it.
    public static float DistanceToBox(float x, float y, float z, float lowX, float lowY, float lowZ, float highX, float highY, float highZ)
    {
        float dx = Math.Max(0f, Math.Max(lowX - x, x - highX));
        float dy = Math.Max(0f, Math.Max(lowY - y, y - highY));
        float dz = Math.Max(0f, Math.Max(lowZ - z, z - highZ));
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // How far either side of its middle a piece feels for the ground: nearly to
    // its ends, along its longer side.
    public static float FootingReach(float length)
    {
        return Math.Max(0.15f, length * 0.5f - 0.3f);
    }

    // How many of a kind may stand in one place, and what counts as one place.
    // Wire and fire steps: one. Sheets and tiles: one, but close side by side and
    // in storeys. The rest: one on the ground and one on top.
    public static void SamePlace(bool single, bool keepsHeight, int stack, float stackRadius, out int most, out float radius, out float height)
    {
        most = single || keepsHeight ? 1 : stack;
        radius = keepsHeight ? 0.5f : stackRadius;
        height = keepsHeight ? 0.5f : 4f;
    }

    // Fire steps run into each other in the corner of a trench, their middles less
    // than a metre apart: only one along another is one too many.
    public const float StepApart = 1f;
    public const float StepTurned = 30f;

    public static bool SameStep(float distance, float degreesApart)
    {
        float turned = Math.Abs(degreesApart) % 180f;
        return distance < StepApart && Math.Min(turned, 180f - turned) < StepTurned;
    }

    // ---- Sandbags: two halves, each a piece of its own once it is built ----

    // Two halves nearer than this (flat) are over or in one another, not side by side.
    public const float HalfReach = 0.77f;

    // Half a wall set down by itself goes on from a line only this near to where it would
    // stand: it is small, and mostly wanted just there.
    public const float HalfSnap = 0.4f;

    // With half a wall in hand he aims at the very ground where the other half is missing,
    // not just past it. At: seen from the middle of the gap, x along the wall.
    public static bool InTheGap(float atX, float atZ)
    {
        return Math.Abs(atX) <= 0.55f && Math.Abs(atZ) <= 0.3f;
    }

    // How many storeys there are where one of these would be: those less than a hand
    // higher than the last are the same one.
    public static int Storeys(System.Collections.Generic.IEnumerable<(float x, float y, float z)> mine,
        System.Collections.Generic.IReadOnlyCollection<(float x, float y, float z)> there, float height)
    {
        int most = 0;

        foreach ((float x, float y, float z) in mine)
        {
            var heights = new System.Collections.Generic.List<float>();

            foreach ((float ox, float oy, float oz) in there)
            {
                float dx = ox - x, dz = oz - z;

                if (dx * dx + dz * dz < HalfReach * HalfReach && Math.Abs(oy - y) <= height)
                {
                    heights.Add(oy);
                }
            }

            heights.Sort();
            int count = 0;

            for (int i = 0; i < heights.Count; i++)
            {
                count += i == 0 || heights[i] - heights[i - 1] > 0.3f ? 1 : 0;
            }

            most = Math.Max(most, count);
        }

        return most;
    }

    // ---- Roofs: from one trench wall or row of sandbags to the one across ----

    // Metres over the ground from end to end; the usual one is the model's own length
    // and what the price, the work and the strength are meant for.
    public const float RoofUsual = 4.7f;
    public const float RoofShortest = 1.5f;
    public const float RoofLongest = 6.5f;
    public const float RoofSteepest = 0.45f;    // up for each metre along: 24 degrees
    public const float RoofRest = 0.18f;        // it goes this far past the middle of what it lies on

    // length 0: the usual one.
    public static float RoofShare(float length) => length <= 0f ? 1f : length / RoofUsual;

    // How high it arches, times the usual: a short one less, a long one more.
    public static float RoofArch(float length) => 0.45f + 0.55f * RoofShare(length);

    public static bool RoofFits(float length, float rise)
    {
        return length > RoofShortest - 0.01f && length < RoofLongest + 0.01f && Math.Abs(rise) < length * RoofSteepest + 0.01f;
    }

    // From the spot on the first (a) towards the one on the second (b), all flat. offX,
    // offZ: straight across each of them, one metre long, either way. If the two lie
    // side by side it goes straight across, at the first spot; else from spot to spot.
    // Out: which way it runs, where it begins and how long it is (0: nowhere).
    public static void RoofAcross(float ax, float az, float aOffX, float aOffZ, float bx, float bz, float bOffX, float bOffZ,
        out float wayX, out float wayZ, out float x, out float z, out float length)
    {
        float dx = bx - ax, dz = bz - az;
        float across = dx * aOffX + dz * aOffZ;

        if (Math.Abs(aOffX * bOffX + aOffZ * bOffZ) > 0.96f)
        {
            float side = across < 0f ? -1f : 1f;
            wayX = aOffX * side;
            wayZ = aOffZ * side;
            length = Math.Abs(across);
        }
        else
        {
            length = (float)Math.Sqrt(dx * dx + dz * dz);
            wayX = length > 0.01f ? dx / length : aOffX;
            wayZ = length > 0.01f ? dz / length : aOffZ;
        }

        length = length < 0.5f ? 0f : length + 2f * RoofRest;
        x = ax - wayX * RoofRest;
        z = az - wayZ * RoofRest;
    }

    // Two roofs lie over each other for more than a bend of the trench needs.
    public static float RoofGive(float degreesApart)
    {
        float turned = Math.Abs(degreesApart) % 180f;
        return Math.Min(turned, 180f - turned) < 12f ? 0.4f : 1.3f;
    }

    // Do two pieces overlap, seen from above, by more than give? Each: its middle,
    // half its size, and how far it is turned (degrees, the way Unity turns).
    public static bool Overlap(float ax, float az, float aHalfX, float aHalfZ, float aYaw,
        float bx, float bz, float bHalfX, float bHalfZ, float bYaw, float give)
    {
        double a = aYaw * Math.PI / 180.0, b = bYaw * Math.PI / 180.0;
        double[] ways = { Math.Cos(a), -Math.Sin(a), Math.Sin(a), Math.Cos(a), Math.Cos(b), -Math.Sin(b), Math.Sin(b), Math.Cos(b) };

        for (int i = 0; i < 8; i += 2)
        {
            double x = ways[i], z = ways[i + 1];
            double reach = aHalfX * Math.Abs(ways[0] * x + ways[1] * z) + aHalfZ * Math.Abs(ways[2] * x + ways[3] * z)
                + bHalfX * Math.Abs(ways[4] * x + ways[5] * z) + bHalfZ * Math.Abs(ways[6] * x + ways[7] * z);

            if (Math.Abs((bx - ax) * x + (bz - az) * z) > reach - give)
            {
                return false;
            }
        }

        return true;
    }

    // How a thing that lies on the ground follows it down. dropX/dropZ: how much
    // further the ground has gone down at its right and front end than at the left
    // and back; apartX/apartZ: metres between those ends. The slope it lies at, no
    // steeper than it can lie.
    public const float SteepestLie = 0.7f;      // 35 degrees
    public const float NarrowestLie = 0.6f;     // a fence does not fall over sideways

    public static float LieSlope(float drop, float apart)
    {
        return apart < NarrowestLie ? 0f : Math.Max(-SteepestLie, Math.Min(SteepestLie, drop / apart));
    }

    // ---- Over an edge ----

    // Higher than a jump, and as high as a man can pull himself up. Under a
    // trench's full depth on purpose (that takes a ladder or a fire step), and
    // under what the server takes for flying.
    public const float ClamberLowest = 0.6f;
    public const float ClamberHighest = 1.65f;

    // Nobody gets over high wire (the user's wish), nor off sandbags put against it: men are
    // stopped this far up, above the wire as well. Bullets and grenades are not.
    public const float WireStopsTo = 2.3f;

    public static bool Clambers(float height) => height >= ClamberLowest && height <= ClamberHighest;

    // ---- Ladders ----

    // Metres a second along the ladder. forward: -1 to 1, the walking keys.
    // facing: 1 looking at the ladder, -1 with his back to it (then the same key
    // that takes him away from it takes him down).
    public static float Climb(float forward, float facing, float speed)
    {
        return Math.Abs(forward) < 0.1f ? 0f : forward * (facing < -0.3f ? -1f : 1f) * speed;
    }

    // Does he take hold? Only by going at it, or he would hang on every ladder
    // he walks past. going: how much of his step is towards it, -1 to 1.
    // above: his feet over its foot.
    public static bool TakesHold(float going, float above, float length, bool grounded)
    {
        return above < length - 0.35f && going > (grounded ? 0.6f : 0.2f);
    }
}
