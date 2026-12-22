using System;

// The Officer's gas: how thick it is, when and where, and what it does to a
// man without his mask. The server (damage) and the clients (what is seen, the
// warning) go by the same numbers. Pure for unit tests.
public static class GasRules
{
    // From the first shell: thickens, hangs, thins out.
    public const float BuildSeconds = 9f;
    public const float HoldSeconds = 45f;
    public const float ThinSeconds = 10f;
    public const float Seconds = BuildSeconds + HoldSeconds + ThinSeconds;

    // Health a second at its thickest: about nine seconds to live.
    public const float DamagePerSecond = 11f;
    public const float TickSeconds = 0.5f;

    // It does not stop dead at the edge of the box.
    public const float EdgeMetres = 6f;

    // Higher than this over the ground he is out of it.
    public const float Height = 5f;

    // Seconds to get the mask on or off, hands busy.
    public const float MaskSeconds = 1.4f;

    // 0 to 1. sinceFirst: seconds since the first shell landed; outside: metres
    // out of the box (StrikeRules.DistanceTo).
    public static float Thickness(float sinceFirst, float outside)
    {
        if (sinceFirst <= 0f || sinceFirst >= Seconds || outside >= EdgeMetres)
        {
            return 0f;
        }

        float time = Math.Min(1f, Math.Min(sinceFirst / BuildSeconds, (Seconds - sinceFirst) / ThinSeconds));
        return time * (1f - Math.Max(0f, outside) / EdgeMetres);
    }

    public static float Damage(float thickness, bool masked, float seconds)
    {
        return masked || thickness <= 0f ? 0f : DamagePerSecond * Math.Min(1f, thickness) * seconds;
    }
}
