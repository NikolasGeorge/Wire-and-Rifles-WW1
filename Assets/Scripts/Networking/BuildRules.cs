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
    // Wire: one. Sheets and tiles: one, but close side by side and in storeys.
    // The rest: one on the ground and one on top.
    public static void SamePlace(bool wire, bool keepsHeight, int stack, float stackRadius, out int most, out float radius, out float height)
    {
        most = wire || keepsHeight ? 1 : stack;
        radius = keepsHeight ? 0.5f : stackRadius;
        height = keepsHeight ? 0.5f : 4f;
    }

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
