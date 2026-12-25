using System;

// What killed him, as far as his body cares.
public enum RagdollCause : byte
{
    Slump = 0,        // bled out, gas, fire, wire: he just goes limp
    Bullet = 1,
    Headshot = 2,     // thrown over backwards
    Buckshot = 4,
    Blow = 5,         // shovel, pickaxe, axe
    Blast = 6
}

// How hard a killing hit throws a body (SoldierRagdoll). Pure for unit tests.
public static class RagdollRules
{
    // He is let lie once every part has been slower than this for RestSeconds,
    // or at the latest after MaxSeconds. Then he costs nothing more.
    public const float RestSpeed = 0.15f;
    public const float RestSeconds = 0.5f;
    public const float MaxSeconds = 7f;

    // A blast at its edge and right beside him, metres a second.
    public const float BlastFar = 6.5f;
    public const float BlastNear = 14f;

    // Bullets throw a man by the damage they do (the user's rule): 75 is the usual, 1 (the
    // semi-auto's when he tuned it, now 60 and a little less); a pistol's or submachine gun's
    // less, the bolt-action's more, the Tankgewehr's most of all.
    public const float UsualDamage = 75f;
    private const float LeastShot = 0.3f, MostShot = 2.7f;
    public static float ShotStrength(float damage) => Math.Max(LeastShot, Math.Min(MostShot, damage / UsualDamage));

    // A load of buckshot, by how much of it hit him.
    public static float BuckshotStrength(float damage) => Math.Max(0.4f, Math.Min(1.2f, damage / 100f));

    // Metres a second, away from what hit him and up. strength: for a shot 1 is the
    // usual one (ShotStrength), for a blast 0 to 1 (BlastStrength).
    public static void Push(RagdollCause cause, float strength, out float along, out float up)
    {
        switch (cause)
        {
            case RagdollCause.Bullet: along = 1.6f * (float)Math.Pow(strength, 1.2); up = 0.2f * strength * strength; return;
            // Not twice as far for twice the damage: he would be off the map.
            case RagdollCause.Headshot: along = 7.5f * (float)Math.Pow(strength, 0.55); up = 2.4f * (float)Math.Pow(strength, 0.55); return;
            case RagdollCause.Buckshot: along = 4.6f * strength; up = strength; return;
            case RagdollCause.Blow: along = 2f; up = 0.3f; return;
            case RagdollCause.Blast: break;
            default: along = 0f; up = 0f; return;
        }

        // The closer, the harder and the steeper.
        strength = Math.Max(0f, Math.Min(1f, strength));
        float speed = BlastFar + (BlastNear - BlastFar) * strength;
        double angle = (38.0 + 8.0 * strength) * Math.PI / 180.0;
        along = speed * (float)Math.Cos(angle);
        up = speed * (float)Math.Sin(angle);
    }

    // Radians a second he turns head over heels in the air.
    public static float Tumble(float strength01) => 2.5f + 3.5f * Math.Max(0f, Math.Min(1f, strength01));

    // A shell throws a man further than a grenade does, however close.
    public static float BlastStrength(float distance, float radius, bool shell)
    {
        float near = radius <= 0f ? 1f : Math.Max(0f, Math.Min(1f, 1f - distance / radius));
        return shell ? 0.5f + 0.5f * near : 0.5f * near;
    }

    // One who lies there dead already, metres a second, by a blast that hurts as
    // far as radius: he is not flung as far off as it hurts. 0 = he stays put.
    public static float Toss(float distance, float radius)
    {
        float reach = Math.Min(radius, TossReach);
        float near = reach <= 0f ? 0f : 1f - distance / reach;
        return near <= 0f ? 0f : TossLeast + (TossMost - TossLeast) * Math.Min(1f, near * 1.15f);
    }

    public const float TossReach = 10f;
    private const float TossLeast = 3f;
    private const float TossMost = 11f;

    // A bullet through one who is dead already: metres a second for the limb it
    // goes through, and for all of him. strength: 1 = a rifle bullet.
    public static void Shot(float strength, out float limb, out float body)
    {
        strength = Math.Max(0f, Math.Min(2f, strength));
        limb = 5f * strength;
        body = 0.9f * strength;
    }
}
