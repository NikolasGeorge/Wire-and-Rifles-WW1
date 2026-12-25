using System;

// What makes a man faster or harder for a while: the Officer's whistle and the
// Medic's morphine. Every number is here. No Unity dependency: unit-tested.
public enum BoostKind : byte
{
    Whistle,
    Morphine
}

public static class BoostRules
{
    public const float Seconds = 30f; // of either (the user's)

    // The whistle: everybody of his side this near him, himself too.
    public const float WhistleRadius = 30f;
    public const float WhistleSpeed = 1.15f;
    public const float WhistleCooldown = 90f;

    // Morphine: for himself or a mate, by hand.
    public const int MorphinesPerLife = 2;
    public const float MorphineSpeed = 1.1f;
    public const float MorphineDamage = 0.75f; // of what hits him, this much counts
    public const float MorphineSelfSeconds = 2f;
    public const float MorphineMateSeconds = 1f;

    // No second one while the first has more than this left.
    public const float TopUpBelow = 5f;

    // Both at once: the quicker one counts, they do not add up.
    public static float Speed(bool whistle, bool morphine)
    {
        return Math.Max(whistle ? WhistleSpeed : 1f, morphine ? MorphineSpeed : 1f);
    }

    public static float Damage(float damage, bool morphine) => morphine ? damage * MorphineDamage : damage;

    // More Officers wait longer, as with the shells they call in.
    public static float WhistleWait(int officers) => WhistleCooldown * StrikeRules.CooldownFactor(officers);

    public static float InjectSeconds(bool onMate) => onMate ? MorphineMateSeconds : MorphineSelfSeconds;

    // The server times the hold; the message to begin may have been a little late.
    public static bool HeldLongEnough(float heldSeconds, bool onMate) => heldSeconds >= InjectSeconds(onMate) * 0.85f;

    public static bool CanInject(bool alive, int left, float secondsLeftInHim) => alive && left > 0 && secondsLeftInHim < TopUpBelow;
}
