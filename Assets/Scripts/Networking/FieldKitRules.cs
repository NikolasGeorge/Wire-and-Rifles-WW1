using System;

// Rules for the soldier's own field kit (slot 4/5 equipment) and for when
// passive health regen runs. No Unity dependency, so the test project
// compiles this file directly.
//
// - Bandages: 2 per life, each heals BandageHeal and starts regen again at
//   once, even under fire, and BandageOverTime more over BandageOverSeconds on
//   top of that regen, fire or no fire. Held down for BandageSelfSeconds on yourself, or
//   BandageMateSeconds on a teammate in front of you.
// - Ammo pouch: one charge, one clip of the class weapon into the reserve
//   (up to the reserve's usual cap); it fills again after one second per
//   round in that clip (5 s for a 5-round clip). It can be given to a
//   teammate instead: a clip of his own weapon.
// - Passive regen stops while you are suppressed and for
//   RegenPauseAfterSuppression after it.
public static class FieldKitRules
{
    public const int BandagesPerLife = 2;
    public const int AmmoPouchCharges = 1;
    public const float BandageHeal = 15f;
    public const float BandageOverTime = 15f;
    public const float BandageOverSeconds = 15f;
    public const int AmmoPouchClips = 1;
    public const float AmmoPouchSecondsPerRound = 1f;

    public const float BandageSelfSeconds = 4f;
    public const float BandageMateSeconds = 1f;

    // How near a teammate must be, and what the server allows on top for
    // both of them moving.
    public const float MateReach = 2.5f;
    public const float MateReachSlack = 1.5f;

    // What a bandage still has to give after this much time. A second one adds
    // its own to what is left of the first.
    public static float BandageLeft(float left, float seconds)
    {
        return Math.Max(0f, left - Math.Max(0f, seconds) * BandageOverTime / BandageOverSeconds);
    }

    public static string BandageWords => "  +" + BandageHeal.ToString("0") + " HP, +" + BandageOverTime.ToString("0") + " OVER " + BandageOverSeconds.ToString("0") + " S";

    public static float BandageSeconds(bool onMate) => onMate ? BandageMateSeconds : BandageSelfSeconds;

    // The server times the hold itself; the start and the end of it may
    // arrive unevenly, so a little short still counts.
    public static bool BandageHeldLongEnough(float heldSeconds, bool onMate)
    {
        return heldSeconds >= BandageSeconds(onMate) * 0.85f;
    }

    // Soonest the same soldier can use a piece of kit again (guards against
    // a double click spending two).
    public const float UseCooldownSeconds = 1f;

    public const float RegenPauseAfterSuppression = 5f;

    // How long one near miss keeps a man suppressed (PlayerSuppression): it
    // adds potentialDamage * perDamage to the level, at most maxPerShooter,
    // which bleeds off at decayPerSecond.
    public static float SuppressionSeconds(float potentialDamage, float perDamage, float maxPerShooter, float decayPerSecond)
    {
        float pulse = Math.Min(Math.Max(0f, potentialDamage) * Math.Max(0f, perDamage), Math.Max(0f, maxPerShooter));
        return decayPerSecond > 0f ? pulse / decayPerSecond : 0f;
    }

    // When regen may run again after suppression lasting suppressedSeconds
    // from now: during it and RegenPauseAfterSuppression after. Never
    // earlier than a pause already running.
    public static float RegenPausedUntil(float now, float pausedUntil, float suppressedSeconds)
    {
        return Math.Max(pausedUntil, now + Math.Max(0f, suppressedSeconds) + RegenPauseAfterSuppression);
    }

    public static bool RegenRuns(float now, float pausedUntil)
    {
        return now >= pausedUntil;
    }

    // Not spent for nothing: no bandage at full health, no pouch with a full
    // reserve.
    public static bool CanBandage(bool alive, int left, float health, float maxHealth)
    {
        return alive && left > 0 && health < maxHealth;
    }

    public static bool CanUseAmmoPouch(bool alive, int left, int reserve, int reserveCap)
    {
        return alive && left > 0 && reserve < reserveCap;
    }

    public static int AmmoPouchRounds(int clipSize)
    {
        return Math.Max(0, clipSize) * AmmoPouchClips;
    }

    // Seconds for a used pouch to fill again: as many as the clip holds.
    public static float AmmoPouchRechargeSeconds(int clipSize)
    {
        return Math.Max(1, clipSize) * AmmoPouchSecondsPerRound;
    }

    public static bool AmmoPouchRecharged(int charges, float now, float readyAt)
    {
        return charges < AmmoPouchCharges && now >= readyAt;
    }
}
