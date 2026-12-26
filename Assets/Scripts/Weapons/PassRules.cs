using System;

// A bullet that goes past close by: does he hear it, when, how loud. Unit-tested.
public static class PassRules
{
    public const float Reach = 7f;              // metres off his ear
    public const float SpeedOfSound = 343f;     // slower ones only whistle
    private const float FromTheGun = 4f;        // nearer than that the shot itself covers it
    private const float ShortOfHim = 1f;        // it struck just before him

    // ear: from the muzzle to his ear; way: where it goes, of length 1. along: how far it has come by then.
    public static bool Passes(float earX, float earY, float earZ, float wayX, float wayY, float wayZ, float distance, out float along, out float off)
    {
        along = earX * wayX + earY * wayY + earZ * wayZ;
        off = (float)Math.Sqrt(Math.Max(0f, earX * earX + earY * earY + earZ * earZ - along * along));
        return along >= FromTheGun && along <= distance + ShortOfHim && off <= Reach;
    }

    public static float Loudness(float off) => 0.6f * (float)Math.Pow(Math.Max(0f, 1f - off / Reach), 1.3);

    public static bool Cracks(float speed) => speed > SpeedOfSound;
}
