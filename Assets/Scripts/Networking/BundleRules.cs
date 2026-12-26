// The bundle grenade (the user's picture): six more heads wired round a stick grenade, to blow up
// what others have built. Heavy: it goes two thirds as far as the others, so whoever throws it
// needs something to get behind. Pure numbers, unit-tested. The burst is a mortar shell's
// (ShellBarrage.ShowCharge).
public static class BundleRules
{
    // Of the speed another grenade gets out of the same arm: about 15 m at best.
    public const float ThrowShare = 0.62f;

    // People: this near it kills outright, then falls off to nothing at BlastRadius.
    public const float DirectHit = 2.5f;
    public const float BlastRadius = 9f;
    public const float MaxDamage = 180f;

    // What is built: one trench wall it lies at (6000 health) comes down, the next ones stand,
    // badly hurt. Wire goes within about 4 m.
    public const float StructureRadius = 5f;
    public const float StructureDamage = 9500f;
    public const float CraterScale = 1.6f; // another grenade 1.2, a howitzer shell 1.8

    // An ammunition box gives another one only so long after he has thrown one, not every 20 s.
    public const float RestockSeconds = 60f;

    // One fewer than he would have of others; out of a satchel one at a time.
    public static int Carried(int others) => System.Math.Max(1, others - 1);
    public static int Taken(GrenadeType grenade) => grenade == GrenadeType.Bundle ? 1 : FieldKitRules.GrenadesTaken;

    // To something built, so many metres from the burst.
    public static float ToStructures(float metres) => metres >= StructureRadius ? 0f : StructureDamage * (1f - metres / StructureRadius);

    // How fast a grenade may leave the hand, if the others may go so fast.
    public static float Fastest(GrenadeType grenade, float others) => grenade == GrenadeType.Bundle ? others * ThrowShare : others;
}
