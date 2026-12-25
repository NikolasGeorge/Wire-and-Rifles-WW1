using System;

// The bayonet charge (after Battlefield 1's, the user's wish): begun while sprinting, faster
// than that and hardly to be turned; whoever is met by the blade is dead. Then he stands
// there for a moment, and out of breath unless he got his man. Pure; unit-tested.
public static class ChargeRules
{
    public const float Seconds = 3f;
    public const float SpeedFactor = 1.3f;       // of a sprint
    public const float TurnDegreesPerSecond = 80f;
    public const float SideShare = 0.25f;        // of a step to the side

    // Begun right in front of him it only hurts.
    public const float FullAfter = 0.5f;
    public const float EarlyDamage = 50f;
    public const float KillDamage = 1000f;

    public const float Reach = 2.1f;             // from his eyes to the point of the blade
    public const float TakedownSeconds = 0.9f;   // rooted, the blade in him
    public const float WindedSeconds = 3f;       // no sprint
    public const float CooldownSeconds = 10f;    // no charge

    // The server's clock and his own are not quite one.
    public const float Grace = 0.75f;

    public static float Damage(float ranFor) => ranFor >= FullAfter ? KillDamage : EarlyDamage;

    // Still running, for the server: he hits a little later there than on his screen.
    public static bool MayHit(float ranFor) => ranFor >= 0f && ranFor <= Seconds + Grace;

    // Two at each other: the last to begin gets the other. Both at once: whoever says so first.
    public static bool Loses(float began, bool otherCharges, float otherBegan, bool faceToFace) =>
        otherCharges && faceToFace && otherBegan > began;

    // How far he may turn in this frame of what the mouse asks for.
    public static float Turn(float wanted, float dt)
    {
        float most = TurnDegreesPerSecond * Math.Max(0f, dt);
        return Math.Max(-most, Math.Min(most, wanted));
    }

    // 1 = just begun, 0 = over.
    public static float Left(float ranFor) => Math.Max(0f, Math.Min(1f, 1f - ranFor / Seconds));
}
