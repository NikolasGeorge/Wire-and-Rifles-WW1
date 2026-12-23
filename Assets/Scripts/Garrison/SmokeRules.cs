using System;

// A cloud of smoke from one canister.
public sealed class SmokeSize
{
    public float Radius;
    public float StartRadius;
    public float GrowSeconds;
    public float Seconds;

    // How it spreads over the ground there (CloudFlow): on open level ground
    // the dome above, and from there down into trenches and holes.
    public FlowStyle Flow;
}

// A smoke grenade's cloud, or a smoke shell's: how big it is at what age and how
// it spreads. The clients draw it (SmokeCloud) and the server makes the garrison
// shoot worse through it (GarrisonManager), from the same SmokeField. Pure for
// unit tests.
public static class SmokeRules
{
    public const float Radius = 5.03f;
    public const float StartRadius = 0.5f;
    public const float GrowSeconds = 1.2f;
    public const float Seconds = 12f;

    public static readonly SmokeSize Grenade = new SmokeSize
    {
        Radius = Radius, StartRadius = StartRadius, GrowSeconds = GrowSeconds, Seconds = Seconds,
        Flow = new FlowStyle { Cell = 1f, Reach = Radius, Tall = 4.8f, Least = 1.3f, GrowSeconds = GrowSeconds, SeepSpeed = 2f, Amount = 1.1f }
    };

    // Twice as wide and more than twice as long: 16 of them have to hide a push.
    public static readonly SmokeSize Shell = new SmokeSize
    {
        Radius = 10.06f, StartRadius = 1f, GrowSeconds = 2.4f, Seconds = 30f,
        Flow = new FlowStyle { Cell = 1.5f, Reach = 10.06f, Tall = 9.6f, Least = 2f, GrowSeconds = 2.4f, SeepSpeed = 3f, Amount = 1.1f }
    };

    public static float RadiusAt(float age) => RadiusAt(age, Grenade);

    // 0 once it is gone.
    public static float RadiusAt(float age, SmokeSize size)
    {
        if (age < 0f || age >= size.Seconds)
        {
            return 0f;
        }

        float t = Math.Min(1f, age / size.GrowSeconds);
        t = t * t * (3f - 2f * t);
        return size.StartRadius + (size.Radius - size.StartRadius) * t;
    }
}
