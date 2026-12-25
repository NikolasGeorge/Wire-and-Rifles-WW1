using System;

// A man on fire (PlayerNetworkHealth, GarrisonManager, BodyFireFx, BurnView). Pure for unit tests.
public static class BurnRules
{
    // The fire touches him twice a second while he stands in it.
    private const float TouchedWithin = 0.8f;
    public static bool InFlames(float secondsSinceTouched) => secondsSinceTouched <= TouchedWithin;

    // The longer he stays in it the worse: from the usual to WorstTimes that. Out of it, it is
    // the usual again, so that whoever runs at once gets off as lightly as ever.
    public const float WorstTimes = 2.5f, WorstAfter = 2.5f;

    public static float DamagePerSecond(float usual, float secondsInFlames, float secondsSinceTouched)
    {
        if (!InFlames(secondsSinceTouched)) return usual;
        return usual * (1f + (WorstTimes - 1f) * Math.Max(0f, Math.Min(1f, secondsInFlames / WorstAfter)));
    }

    // Whoever falls while he burns goes on burning so long, and is black after CharSeconds.
    public const float BodySeconds = 7f, CharSeconds = 3.5f;
}
