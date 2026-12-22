using System;

// A cloud of smoke from one canister.
public sealed class SmokeSize
{
    public float Radius;
    public float StartRadius;
    public float GrowSeconds;
    public float Seconds;
}

// A smoke grenade's cloud, or a smoke shell's: how big it is at what age, and whether a line of
// fire goes through it. The clients draw it (ExplosionFx) and the server
// makes the garrison shoot worse through it (GarrisonManager), from the same
// numbers. Pure for unit tests.
public static class SmokeRules
{
    public const float Radius = 4.5f;
    public const float StartRadius = 0.5f;
    public const float GrowSeconds = 1.2f;
    public const float Seconds = 12f;

    public static readonly SmokeSize Grenade = new SmokeSize { Radius = Radius, StartRadius = StartRadius, GrowSeconds = GrowSeconds, Seconds = Seconds };

    // Twice as wide and more than twice as long: 16 of them have to hide a push.
    public static readonly SmokeSize Shell = new SmokeSize { Radius = 9f, StartRadius = 1f, GrowSeconds = 2.4f, Seconds = 30f };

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

    // Whether the line from a to b, both measured from the cloud's centre,
    // touches it anywhere (either end inside counts).
    public static bool Crosses(float ax, float ay, float az, float bx, float by, float bz, float radius)
    {
        if (radius <= 0f)
        {
            return false;
        }

        float dx = bx - ax, dy = by - ay, dz = bz - az;
        float length = dx * dx + dy * dy + dz * dz;
        float t = length < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, -(ax * dx + ay * dy + az * dz) / length));
        float x = ax + dx * t, y = ay + dy * t, z = az + dz * t;
        return x * x + y * y + z * z <= radius * radius;
    }
}