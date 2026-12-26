using System;

// Why a side cannot come in through its dugout right now.
public enum DugoutState : byte
{
    Open,
    BeingBuilt,
    PointLost,      // the enemy holds the objective it stands in, or nobody does
    EnemyClose,
    GasOrFire,      // in it
    Full,           // no room for one more man
    BlownUp         // its doorway is full of rubble until somebody repairs it
}

// The dugout: a room in the ground an engineer builds in an objective that his side
// holds, through which it can come in. A choice beside the objective's own spawn, never
// in its place. Pure for unit tests.
//
// What it is for: the objective's own spawn closes as soon as an enemy sets foot on the
// point; the dugout stays open until he is close to it. So the side that has dug in can
// still bring men up while it is fought over, and the enemy has to find it and clear it.
public static class DugoutRules
{
    // ---- Coming in ----

    public const int MostInside = 4;            // men it has room for at a time
    public const float EnemyWithin = 9f;        // metres from its middle: closed
    public const float EnemyAbove = 4f;         // not one far over it on a bridge
    public const float SecondsBetween = 1.5f;   // one after the other, through one door

    // The first that applies, the ones the side can do least about first.
    public static DugoutState StateOf(bool complete, bool blownUp, bool pointHeld, bool enemyClose, bool gasOrFire, int inside)
    {
        return !complete ? DugoutState.BeingBuilt
            : blownUp ? DugoutState.BlownUp
            : !pointHeld ? DugoutState.PointLost
            : enemyClose ? DugoutState.EnemyClose
            : gasOrFire ? DugoutState.GasOrFire
            : inside >= MostInside ? DugoutState.Full
            : DugoutState.Open;
    }

    public static bool IsClose(float x, float y, float z)
    {
        return Math.Abs(y) < EnemyAbove && x * x + z * z < EnemyWithin * EnemyWithin;
    }

    // On the deploy map, under its marker.
    public static string Words(DugoutState state)
    {
        switch (state)
        {
            case DugoutState.BeingBuilt: return "BEING BUILT";
            case DugoutState.PointLost: return "POINT LOST";
            case DugoutState.EnemyClose: return "ENEMY CLOSE";
            case DugoutState.GasOrFire: return "GAS OR FIRE";
            case DugoutState.Full: return "FULL";
            case DugoutState.BlownUp: return "BLOWN UP";
            default: return "DUGOUT";
        }
    }

    // Painted over its door.
    public static string Name(string letter, bool central)
    {
        return string.IsNullOrEmpty(letter) ? central ? "UNTERSTAND" : "COY. H.Q." : central ? letter + "-KOMPANIE" : letter + " COY. H.Q.";
    }

    // ---- Its shape, in its own axes: x across, z in from the door, y from its sill ----
    //
    // The door is on the level of the trench, stairs lead down to a room that lies under
    // the ground as a whole (the user's wish). The terrain over the room stays as it is;
    // only where the stairs pass through it there is a hole, under a low heap of earth.

    public const float DoorHalf = 0.6f, DoorTall = 1.95f;
    public const float FrontHalf = 1.525f;      // as long as a trench wall
    public const float FrontTop = 2.5f;
    public const float StairHalf = 0.65f, StairFrom = 0.35f, StairTo = 2.9f;
    public const float Down = 1.8f;             // from the sill to the floor of the room
    public const int Steps = 9;
    public const float RoomHalf = 1.5f, RoomFrom = StairTo, RoomTo = 5.7f, RoomTall = 2.15f;
    public const float StairSlope = Down / (StairTo - StairFrom);

    // The cloth in the door ends at the knee: whoever has come in sees the legs of the
    // enemies who wait for him up there (the user's wish).
    public const float ClothFrom = 0.5f;

    public static float Floor(float z) => -Math.Min(Down, Math.Max(0f, z - StairFrom) * StairSlope);

    public static float Ceiling(float z)
    {
        return z >= RoomFrom ? RoomTall - Down : 2.12f - Math.Max(0f, z - StairFrom - 0.3f) * StairSlope;
    }

    // Of the earth heaped over the stairs, over their middle: level behind the bags, then
    // down with the stairs, without an edge.
    public static float HeapTop(float z)
    {
        const float level = FrontTop + 0.1f, round = 0.5f;
        float down = Ceiling(z - 0.9f) + 0.5f, both = Math.Max(0f, round - Math.Abs(level - down)) / round;
        return Math.Min(level, down) - both * both * round * 0.25f;
    }

    // The earth heaped over it, on into the ground to all sides. No straight slope and no
    // edge (the user's wish: soft): it bends down, and out again at its foot, never steeper
    // than a man walks but in front, beside the bags.
    public const float HeapHalf = 6.6f, HeapBack = 6.2f, HeapFront = -0.36f;
    private const float HeapDrop = 3.1f, HeapFoot = -0.9f;

    public static float HeapAt(float x, float z)
    {
        float aside = Math.Abs(x), out2 = Math.Min(1f, Math.Max(0f, aside - 1.3f) / (HeapHalf - 1.3f)), behind = Math.Max(0f, z - 3.6f);
        float height = HeapTop(z) - HeapDrop * (0.45f * out2 + 0.55f * Smooth(out2)) - 0.6f * behind * behind / (behind + 0.5f);
        float uneven = 0.07f * Uneven(x * 0.8f, z * 0.8f) + 0.02f * Uneven(x * 2.4f + 9f, z * 2.4f);

        if (aside > 1.5f)
        {
            // Hidden by the bags close to them, further out it slopes back.
            float till = 0.35f + 0.75f * Smooth((aside - 1.5f) / 1.3f), up = Smooth((z - HeapFront) / (till - HeapFront));
            height = HeapFoot + (height + uneven * Math.Min(1f, (aside - 1.5f) * 2.5f) - HeapFoot) * up;
        }
        else
        {
            // Never lower over the stairs: the ground is open there.
            height += Math.Abs(uneven) * 0.5f * Math.Min(1f, (1.5f - aside) * 2.5f);
        }

        // Nor through the roof of the room.
        float over = Math.Min(1f, Math.Max(0f, 2.4f - aside) / 0.4f) * Math.Min(1f, Math.Max(0f, z - 2.6f) / 0.3f);
        return Math.Max(height, height + (RoomTall - Down + 0.42f - height) * over);
    }

    private static float Smooth(float share)
    {
        share = Math.Min(1f, Math.Max(0f, share));
        return share * share * (3f - 2f * share);
    }

    // Heap and ground run into each other: the higher of both, and where they are about as
    // high a little more. swell: metres apart from which on there is none of that.
    public const float Swell = 0.8f;

    public static float Swelling(float heap, float ground, float swell)
    {
        float both = Math.Max(0f, swell - Math.Abs(heap - ground)) / swell;
        return Math.Max(heap, ground) + both * both * swell * 0.25f;
    }

    // -1 to 1, the same for everybody; smooth from one metre to the next.
    public static float Uneven(float x, float z)
    {
        int cellX = (int)Math.Floor(x), cellZ = (int)Math.Floor(z);
        float alongX = x - cellX, alongZ = z - cellZ;
        alongX *= alongX * (3f - 2f * alongX);
        alongZ *= alongZ * (3f - 2f * alongZ);
        float near = Spread(cellX, cellZ) + (Spread(cellX + 1, cellZ) - Spread(cellX, cellZ)) * alongX;
        float far = Spread(cellX, cellZ + 1) + (Spread(cellX + 1, cellZ + 1) - Spread(cellX, cellZ + 1)) * alongX;
        return near + (far - near) * alongZ;
    }

    private static float Spread(int x, int z)
    {
        unchecked
        {
            uint mixed = (uint)(x * 374761393 + z * 668265263);
            mixed = (mixed ^ (mixed >> 13)) * 1274126177u;
            return ((mixed ^ (mixed >> 16)) & 0xffff) / 32767.5f - 1f;
        }
    }

    // ---- What goes on and beside it ----

    // A roof over the trench may lie on its front, straight over the door. Its underside,
    // z metres before (minus) or behind the door, over the sill: a man has to get in and
    // out under it, and it does not go through the earth.
    public const float HeadRoom = 1.85f;

    public static bool RoofClears(float under, float z) => z < -0.9f || under >= (z <= 0.4f ? HeadRoom : 2.2f);

    // Where a man comes in, one of MostInside, looking to the stairs.
    public static void Spot(int which, out float x, out float z)
    {
        x = which % 2 == 0 ? -0.75f : 0.75f;
        z = which < 2 ? 3.6f : 4.85f;
    }

    public static bool IsInside(float x, float y, float z, float more = 0f)
    {
        return z > -more && z < RoomTo + more && Math.Abs(x) < (z > RoomFrom - more ? RoomHalf : StairHalf) + more
            && y > Floor(z) - 0.6f && y < Ceiling(z) + 0.3f;
    }

    // In it, or in its doorway where the rubble comes down.
    public static bool IsBuried(float x, float y, float z) => z > 0f && IsInside(x, y, z, 0.3f);

    // ---- Which way it faces ----

    // Always the same way, its door to the enemy, however the trench runs that somebody has
    // dug (the user's wish: left to themselves everybody would have it look to their own
    // rear, where nobody who attacks ever sees it). Degrees it may be off, for rounding.
    public const float FacingWithin = 2f;

    // yaw: into it, as it is placed; toEnemy: from his base to the enemy's.
    public static bool FacesEnemy(float yaw, float toEnemy)
    {
        float off = Math.Abs((yaw + 180f - toEnemy) % 360f);
        return Math.Min(off, 360f - off) <= FacingWithin;
    }

    // ---- How deep ----

    public const float Deepest = 1.6f, Shallowest = 0.8f;
    public const float BankFrom = 1.2f;         // ground this much higher than what lies before it: straight into it
    public const float BankMost = 2.3f;
    public const float LevelBefore = 0.35f, RiseBefore = 0.6f;     // in a trench the ground before the door goes down or up no more than this
    public const float ApronLong = 1.9f;        // so far before the door it is made even
    public const float DropBefore = 0.5f;       // and nowhere near it is it lower than this
    public const float EarthOver = 0.8f;        // over the sill: the ground hides the room's roof
    public const float RampSlope = 0.55f;       // its own way down to the door, where there is no trench
    public const float RampHalf = 0.95f;
    public const float RampFlat = 0.7f;         // metres before the door that are level

    public static bool IsBank(float ground, float before) => ground - before >= BankFrom && ground - before <= BankMost;

    // In a trench: the ground 1.1 m before the door, and 1.9 m.
    public static bool EvenBefore(float before, float further) => further - before <= RiseBefore && before - further <= LevelBefore;

    // Heights of the ground over the stairs and before the door, and how deep it may be
    // dug there. floor: the height of its sill; ramp: it needs a way down of its own.
    // False: it does not go deep enough.
    public static bool TryFloor(float ground, float before, float allowed, out float floor, out bool ramp)
    {
        if (IsBank(ground, before))
        {
            // Beside a trench the ground may be dug to the trench's floor.
            floor = before;
            ramp = false;
            return true;
        }

        floor = ground - Math.Min(allowed, Deepest);
        ramp = before > floor + 0.05f;

        // Before a cliff there would be a step out of the door.
        return allowed >= Shallowest && before > floor - 0.5f;
    }

    // before: the height of the ground in front of the door.
    public static float RampLong(float before, float floor) => RampFlat + Math.Max(0f, before - floor) / RampSlope;

    // The ground after it has been dug out, at a spot in its axes; now: as it is, or was
    // if nothing is to be done there. Only its front and the way down are cut into it.
    // Over the room somebody may have dug meanwhile: that is filled up again.
    public static float Dug(float x, float z, float floor, bool ramp, float now)
    {
        float aside = Math.Abs(x);

        if (aside < FrontHalf && z > -0.35f && z < 1.2f)
        {
            return Math.Min(now, floor);
        }

        if (aside < RoomHalf + 0.6f && z >= RoomFrom - 0.6f && z < RoomTo + 0.6f)
        {
            return Math.Max(now, floor + EarthOver);
        }

        if (z > 0f || z < -8f)
        {
            return now;
        }

        // Its way down, or a hump before it. The sides lean back so that a man can walk up them.
        float slope = Math.Max(0f, -z - RampFlat) * RampSlope + Math.Max(0f, aside - RampHalf) * DigRules.WalkSlope;

        if (ramp || z > -ApronLong)
        {
            now = Math.Min(now, floor + slope);
        }

        // A hollow is filled up: nobody has to climb in at the door.
        return Math.Max(now, floor - 0.1f - slope);
    }

    // Whether the ground there has to be open for the stairs. height: of the ground, over the sill.
    public static bool IsHole(float x, float z, float height)
    {
        return Math.Abs(x) < StairHalf + 0.1f && z > StairFrom + 0.05f && z < RoomFrom + 0.4f && height > Floor(z) - 0.05f && height < Ceiling(z) + 0.25f;
    }

    // Nobody moves any earth over it, and beside it only in a slope away from it: metres
    // from what is held.
    public const float HeldHalf = RoomHalf + PitWider, PitWider = 0.75f;

    public static float FromHeld(float x, float z)
    {
        float dx = Math.Max(0f, Math.Abs(x) - HeldHalf), dz = Math.Max(0f, Math.Max(-0.35f - z, z - RoomTo - PitWider));
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }

    // What is left of it: a hole with sides one can walk up, deepest over the stairs.
    // Only the ground behind its front gives way, not the floor of a trench before it.
    public const float RuinReach = 5.5f;

    public static float Ruin(float x, float z, float floor, float now)
    {
        if (z < -0.3f)
        {
            return now;
        }

        float dx = Math.Max(0f, Math.Abs(x) - 0.6f), dz = Math.Max(0f, Math.Abs(z - 1.4f) - 0.9f);
        return Math.Min(now, floor + 0.35f + (float)Math.Sqrt(dx * dx + dz * dz) * 0.62f);
    }

    // ---- Price and strength ----

    public const int Cost = 100;                // and again to repair one that was blown up
    public const float BuildSeconds = 100f;     // of one man with bare hands; an engineer half, with a toolbox a quarter
    public const float Health = 9000f;

    // Nothing from outside does it any harm, no shell either (the user's rule). One grenade
    // that bursts down in it, in the room or on the lower half of the stairs, blows it up:
    // frag, stick, bundle or fire. It is not gone then: its doorway is full of rubble and whoever
    // was in it is dead, but what was built round it can stay, and it can be repaired.
    public const float BlownUpFrom = StairFrom + (StairTo - StairFrom) * 4f / Steps;

    public static bool IsBlownUpBy(GrenadeType grenade, float x, float y, float z)
    {
        return (grenade == GrenadeType.Frag || grenade == GrenadeType.Stick || grenade == GrenadeType.Bundle || grenade == GrenadeType.Incendiary) && z >= BlownUpFrom && IsInside(x, y, z, 0.15f);
    }
}
