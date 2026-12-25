using System;

// The Flame Trooper's fire (BoltActionRifle.Flame.cs): a cone that opens out, what it leaves
// burning on the ground, and the charged shot. What a tongue does is in WeaponProfiles, how long
// a man burns in EliteRules. Pure for unit tests.
public static class FlameRules
{
    // The cone: as thick as an arm where it leaves the lance, twice his width at its far end.
    public const float Mouth = 0.25f, EndRadius = 2f;
    public static float RadiusAt(float metres) => Mouth + (EndRadius - Mouth) * Math.Max(0f, Math.Min(1f, metres / WeaponProfiles.FlameRange));

    // Whether some part of him is in it: along = metres down its middle, aside = metres off it.
    private const float HalfAMan = 0.3f;
    public static bool Licks(float along, float aside, float reach) => along > 0f && along <= reach + HalfAMan && aside <= RadiusAt(along) + HalfAMan;

    // What lands on the ground burns on there and creeps as a fire grenade's does, a smaller one
    // (4.47 m and 10 s). One at a time, and not where one of his is burning well still.
    public const float PoolRadius = 2.6f, PoolSeconds = 6f, PoolEvery = 0.5f, PoolApart = 1.4f, PoolFresh = 3.5f;
    public const float FallsFrom = 5f; // higher over the ground than that it is burnt out before it is down
    public static bool LaysPool(float sinceLast, float toNearestFresh) => sinceLast >= PoolEvery && toNearestFresh >= PoolApart;

    // Nothing pins like it (the user's wish): a third of a second and he has all of it, and there
    // is no cover from it (PlayerSuppression). Who stands in what burns is pinned as badly.
    public const float InThePool = 200f;

    // The charged shot (his wish): the right button held for so long, let go. Hits like a bolt
    // action: one to a man's body and he is down.
    public const float ChargeSeconds = 1f;
    public const int ChargeFuel = 25;
    public const float ShotDamage = 100f, ShotRange = 45f, ShotSpeed = 140f, ShotPins = 5f;
    public const float ShotSpread = 0.12f; // of the flame's own
    public const float ShotRest = 0.4f;    // till it burns again

    public static float Charge(float heldSeconds) => Math.Max(0f, Math.Min(1f, heldSeconds / ChargeSeconds));
    public static bool CanCharge(int fuel) => fuel >= ChargeFuel;
    public static float ShotTravel(float metres) => metres / ShotSpeed;

    // The server did not see the button go down, only that nothing came out of it for so long.
    public static bool HeldLongEnough(float sinceLastFlame) => sinceLastFlame >= ChargeSeconds * 0.8f;
}
