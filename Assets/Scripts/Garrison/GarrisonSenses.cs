using System;

// What a garrison soldier sees, hears and remembers, so that he is a man at a window and not a machine (the user,
// 25 December 2026: "how can we get the bunker bots to feel more real", all six of the ideas; and "they turn like bots
// when flanking"). The numbers only, GarrisonManager.Senses.cs goes by them. No Unity dependency: unit-tested.
public static class GarrisonSenses
{
    // ---- Noticing ----

    // From the moment he could see a man to the moment he has. Quick for one who runs, shoots or is near; one who
    // crouches still far off is a while in the open before anybody knows (with AimSeconds up to 3 s; it was 0.8 to 1.1
    // for everybody). As it changes what he does, so does the pace: it adds up (GarrisonManager.ServerNotice).
    public const float StillSpeed = 0.4f;
    public const float SprintSpeed = 4.5f;
    public const float ShotShowsSeconds = 1.5f;     // his flash and smoke give him away for so long
    public const float LongestSeconds = 2.6f;
    public const float SmokeTimes = 2.5f;           // through smoke or gas

    public static float NoticeSeconds(float distance, float speed, bool crouched, bool shotLately, bool throughSmoke)
    {
        float hidden = shotLately ? 0.1f
            : speed >= SprintSpeed ? 0.25f
            : speed < StillSpeed ? (crouched ? 2.2f : 1.1f)
            : crouched ? 1.3f : 0.6f;
        float seconds = 0.35f + hidden * Math.Max(0f, distance) / 100f;
        return Math.Min(LongestSeconds, throughSmoke ? seconds * SmokeTimes : seconds);
    }

    // Then his gun has to come up. expected: it lies on that spot already.
    public static float AimSeconds(GarrisonRole role, bool expected) => expected ? 0.15f : role == GarrisonRole.Lmg ? 0.55f : 0.4f;

    // ---- Remembering ----

    // A man who goes out of sight: his gun stays on the spot for so long, the gunner puts one burst on it. Whoever shows
    // there again is expected (half a second and he is shot at); a few metres further on he has to be noticed anew.
    public const float HoldSeconds = 3.5f;
    public const float ExpectedSeconds = 0.35f;
    public const float ExpectedMetres = 2.5f;
    public const float ExpectedDegrees = 2.5f;

    public static bool Expected(float metresOff, float degreesOff) => metresOff <= ExpectedMetres || degreesOff <= ExpectedDegrees;

    // ---- Whom he takes ----

    // Lower is better: the nearest, but he keeps the man he is on unless another is much closer, leaves to the man beside
    // him the one that one has, and the gunner would rather have several together (around: how many more are with him).
    public static float TargetScore(GarrisonRole role, float distance, bool isCurrentTarget, bool mateHasHim = false, int around = 0)
    {
        float score = distance * (isCurrentTarget ? 0.6f : 1f) * (mateHasHim ? 2f : 1f);
        return role == GarrisonRole.Lmg ? score * (1f - 0.12f * Math.Min(3, Math.Max(0, around))) : score;
    }

    public const float TogetherMetres = 5f;

    // ---- Hearing ----

    // Steps carry this far to the men in a bunker, from its middle; at a crouch, or aiming, nobody hears them.
    public const float LoudSpeed = 2.9f;
    public const float StepsMetres = 7f;

    // A shot: every idle man within the first turns his head to it; one of them turns round if it falls right behind him.
    public const float ShotMetres = 30f;
    public const float ShotBehindMetres = 12f;

    // He makes up his mind, turns, looks for a moment and goes back to his window; then nobody there does it again for a while.
    public const float GlanceDelay = 0.5f;
    public const float GlanceSeconds = 1.2f;
    public const float GlanceAgain = 5f;

    // ---- Danger ----

    // A grenade that comes to lie this near, in sight: away from the window till it has gone off. (What it does to him is
    // as ever: it only keeps him from shooting.)
    public const float GrenadeMetres = 5f;
    public const float AfterGrenade = 0.4f;

    // The man beside him falls. roll 0..1.
    public static float ShockSeconds(float roll) => 0.7f + 0.7f * Math.Max(0f, Math.Min(1f, roll));

    // ---- Each his own ----

    // How quick this one is against the others: 0.85 to 1.2 times as long. The same every round.
    public static float Pace(int post) => 0.85f + 0.035f * (Math.Abs(post) * 37 % 11);
}
