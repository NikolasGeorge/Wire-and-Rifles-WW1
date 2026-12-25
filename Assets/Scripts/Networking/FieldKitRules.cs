using System;

// Rules for the soldier's own field kit (slot 4/5 equipment) and for when
// passive health regen runs. No Unity dependency, so the test project
// compiles this file directly.
//
// - Bandages: 2 per life, each heals 10 a second for 10 seconds, fire or no fire, and
//   starts regen again at once. Held down for BandageSelfSeconds on yourself, or
//   BandageMateSeconds on a teammate in front of you.
// - Ammo pouch: one charge, one clip of the class weapon into the reserve
//   (up to the reserve's usual cap); it fills again after one second per
//   round in that clip (5 s for a 5-round clip). It can be given to a
//   teammate instead: a clip of his own weapon.
// - Taken from a teammate, walking up to him and pressing Interact (the user, after
//   Battlefield 4): a bandage from a Medic, a clip from a Support, two grenades from an
//   Engineer. It costs him nothing; whoever takes has to wait before he can again.
// - Passive regen stops while you are suppressed and for
//   RegenPauseAfterSuppression after it.
public static class FieldKitRules
{
    public const int BandagesPerLife = 2;
    public const int AmmoPouchCharges = 1;
    public const float BandageOverTime = 100f;
    public const float BandageOverSeconds = 10f;
    public const int AmmoPouchClips = 1;
    public const float AmmoPouchSecondsPerRound = 1f;

    public const float BandageSelfSeconds = 4f;
    public const float BandageMateSeconds = 1f;

    // How near a teammate must be, and what the server allows on top for
    // both of them moving.
    public const float MateReach = 2.5f;
    public const float MateReachSlack = 1.5f;

    // Till the same man can take the next one, from whomever.
    public const float BandageAgainSeconds = 20f;
    public const float GrenadesAgainSeconds = 60f;

    // Out of the satchel at once, over what he usually carries too (at most this much over).
    public const int GrenadesTaken = 2;

    // An ammunition box gives one grenade back in this time (it was 2 s; the user wants it
    // slower).
    public const float GrenadeRestockSeconds = 20f;

    public static int GrenadesAfterTaking(int have, int usual) => Math.Max(have, Math.Min(have + GrenadesTaken, usual + GrenadesTaken));

    // A new one only once the last has done half its work.
    public static bool BandageStillWorks(float left) => left > BandageOverTime * 0.5f;

    // What a bandage still has to give after this much time.
    public static float BandageLeft(float left, float seconds)
    {
        return Math.Max(0f, left - Math.Max(0f, seconds) * BandageOverTime / BandageOverSeconds);
    }

    public static string BandageWords => "  +" + (BandageOverTime / BandageOverSeconds).ToString("0") + " HP A SECOND FOR " + BandageOverSeconds.ToString("0") + " s";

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
