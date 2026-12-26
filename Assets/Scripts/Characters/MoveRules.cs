using System;

// The weight of his body: how soon he is as fast as he wants to be, and what he hops over. How fast
// that is (Player prefab, WeaponProfiles) is not decided here. Unit-tested.
public static class MoveRules
{
    // Metres a second gained or lost in a second. A walk is reached, or stopped, in 0.1 s, the other way
    // round takes 0.2; from a full run he goes on for half a metre.
    public const float Push = 35f;

    // His speed after this frame, from what it was to what he wants (metres a second, east and north).
    public static (float x, float z) Toward(float x, float z, float wantedX, float wantedZ, float dt)
    {
        float offX = wantedX - x, offZ = wantedZ - z, off = (float)Math.Sqrt(offX * offX + offZ * offZ), step = Push * Math.Max(0f, dt);
        return off <= step || off < 0.0001f ? (wantedX, wantedZ) : (x + offX / off * step, z + offZ / off * step);
    }

    // ---- Over sandbags ----

    // How high over his feet (what is lower a jump does), and how thick the way he goes over it: one row,
    // also at a slant, but not along the whole of it.
    public const float VaultLowest = 0.4f, VaultHighest = 1.25f, VaultThickest = 1.15f;

    public static bool Vaults(float height, float thick) => height >= VaultLowest && height <= VaultHighest && thick <= VaultThickest;

    // From how far off he goes for it: at a run early enough to be up as he gets there.
    public static float VaultReach(float speed) => 0.95f + 0.16f * Math.Max(0f, Math.Min(6f, speed));

    // What he keeps of his run (metres a second), and what he does it with from standing.
    public static float VaultSpeed(float speed) => Math.Max(3f, 0.8f * speed);

    // Up, gently at the end; left = metres still to go.
    public const float VaultRise = 4.6f;
    public static float VaultUp(float left) => left <= 0f ? 0f : Math.Min(VaultRise, 1.2f + 14f * left);

    // Along meanwhile: no faster than that he is up when he gets there. ahead = metres to the bags.
    public static float VaultAlong(float speed, float ahead, float left)
    {
        return left <= 0.06f ? speed : Math.Max(0f, Math.Min(speed, ahead / (left / VaultRise + 0.07f)));
    }
}
