using System;

// The Officer's fire support, with no Unity dependency so the test project
// compiles this file directly. The server and every client work out the same
// shells from the seed the server picks: the server for the damage, the
// clients for what is seen and heard.
//
// Every number to tune is in the table below.

// Sent between client and server: the values are part of the network protocol,
// and the order is that of the menu.
public enum StrikeType : byte
{
    Howitzer = 0,
    Mortar = 1,
    Smoke = 2,
    Gas = 3,
    Flare = 4,
    Creeping = 5
}

// What a shell does where it lands.
public enum StrikeEffect
{
    Blast,
    Smoke, // a cloud (SmokeRules.Shell)
    Gas,   // all of them together one field of gas (GasRules)
    Flare  // hangs in the air and shows the enemy under it
}

// How the pattern lies on the ground.
public enum StrikeLie
{
    // Round the mark: a circle.
    Round,

    // Roughly on the edge of that circle, close enough to shut it, and a few
    // anywhere inside (StrikeStats.Inside).
    Ring,

    // A box across the whole front, at the depth of the mark.
    AcrossTheFront,

    // A box from the officer's side up to the mark, the way he looks at it.
    UpToTheMark
}

public struct StrikeShell
{
    // Seconds after the first shell that it lands.
    public float Time;

    // Metres from the mark: X to the right, Z ahead (north for a circle).
    public float X;
    public float Z;

    // 0 to 1: picks how it looks among StrikeStats.Looks.
    public float Look;
}

// A shell some seconds before it lands, measured from where it will.
public struct StrikeFlight
{
    // Metres short of the spot, towards the guns, and above it.
    public float Back;
    public float Up;

    // How fast it goes, in metres a second.
    public float Forward;
    public float Down;
}

public sealed class StrikeStats
{
    public string Name;
    public string KillLabel; // kill feed
    public string Pattern;   // menu: how many of what, how wide
    public int Shells;
    public StrikeEffect Effect;
    public StrikeLie Lie;

    // Round: metres from the mark that shells land in, the whole way round.
    // Ring: metres from the mark that they land at, more or less.
    public float Radius;

    // Ring: this many more land inside it, the least and the most.
    public int InsideLeast;
    public int InsideMost;

    public bool IsCircle => Lie == StrikeLie.Round || Lie == StrikeLie.Ring;

    // A box: half its width, and how far it reaches behind the mark and past it.
    public float HalfWidth;
    public float Behind;
    public float Beyond;

    // They land from the near end to the far one, not all over the place.
    public bool Creeps;

    // Metres over the ground that they burst.
    public float BurstHeight;

    // One of the shells lands right on the mark.
    public bool OneOnTheMark;

    // Seconds from the call to the first shell: the least, and more for every
    // metre between the officer and the mark.
    public float MinDelay;
    public float DelayPerMetre;

    // Seconds from the first shell to the last.
    public float Lasts;

    // Seconds before the same officer can call this one again, if he is the only one.
    public float Cooldown;

    // Seconds that it lies in the ground before it goes off (the user, 26 December 2026: "what if shells hit the ground
    // first and then exploded"): the howitzers' alone, 0 = as it lands. A thud, and a moment to get down or away.
    public float Fuse;

    // A shell this close to a man, in metres, kills him outright: no downed
    // state, whatever his health. 0 = it bursts in the air.
    public float DirectHit;

    // Each shell. Falls off to nothing at BlastRadius; cover stops it.
    public float BlastRadius;
    public float MaxDamage;
    public float StructureDamage;
    public float CraterScale; // TerrainDigManager.ServerAddCrater

    // How it comes in, for the look only: metres a second as it lands, and how
    // steeply (90 = straight down). Slower than the real thing, to be seen.
    public float FallSpeed;
    public float FallAngle;

    // Flare and red smoke on the mark for the enemy, blue for his own side.
    // Without it only his own side sees a little blue smoke.
    public bool WarnsEnemy;

    // Names of the ShellBarrage kinds it is drawn with.
    public string[] Looks;
}

public static class StrikeRules
{
    // Choices in the menu; the ones past the table are still to come.
    public const int MenuSlots = 6;

    private static readonly StrikeStats[] Table =
    {
        new StrikeStats
        {
            Name = "Howitzer Barrage", KillLabel = "Howitzer", Pattern = "16 shells, 90 m wide",
            Shells = 16, Radius = 45f, OneOnTheMark = false,
            MinDelay = 5f, DelayPerMetre = 1f / 12.5f, Lasts = 8f, Cooldown = 240f,
            Fuse = 0.5f, DirectHit = 4f, BlastRadius = 12f, MaxDamage = 220f, StructureDamage = 3000f, CraterScale = 1.8f,
            FallSpeed = 85f, FallAngle = 55f,
            WarnsEnemy = true, Looks = new[] { "Howitzer", "Heavy", "Black smoke" }
        },
        new StrikeStats
        {
            Name = "Mortar Strike", KillLabel = "Mortar", Pattern = "4 shells, 30 m wide",
            Shells = 4, Radius = 15f, OneOnTheMark = true,
            MinDelay = 2.5f, DelayPerMetre = 1f / 50f, Lasts = 2.4f, Cooldown = 120f,
            DirectHit = 2.5f, BlastRadius = 8f, MaxDamage = 160f, StructureDamage = 1500f, CraterScale = 1.2f,
            FallSpeed = 48f, FallAngle = 75f,
            WarnsEnemy = false, Looks = new[] { "Mortar" }
        },
        new StrikeStats
        {
            // A wall of smoke the whole way round the mark, about 13.5 m from one
            // cloud (SmokeRules.Shell, 10 m) to the next, and a few within. No
            // blast: only a man a shell lands on is hurt by it.
            Name = "Smoke Barrage", KillLabel = "Smoke shell", Pattern = "A rough ring, 75 m wide",
            Shells = 18, InsideLeast = 2, InsideMost = 6, Lie = StrikeLie.Ring, Radius = 37.5f, Effect = StrikeEffect.Smoke,
            MinDelay = 5f, DelayPerMetre = 1f / 12.5f, Lasts = 6f, Cooldown = 150f,
            FallSpeed = 85f, FallAngle = 55f,
            WarnsEnemy = true, DirectHit = 1.5f, Looks = new[] { "Smoke shell" }
        },
        new StrikeStats
        {
            // From one end of a front trench to the other, inside the map.
            Name = "Gas Barrage", KillLabel = "Gas shell", Pattern = "A whole trench line, 52 m deep",
            Shells = 30, Lie = StrikeLie.AcrossTheFront, HalfWidth = 120f, Behind = 26f, Beyond = 26f, Effect = StrikeEffect.Gas,
            MinDelay = 5f, DelayPerMetre = 1f / 12.5f, Lasts = 8f, Cooldown = 480f,
            FallSpeed = 85f, FallAngle = 55f,
            WarnsEnemy = true, DirectHit = 1.5f, Looks = new[] { "Gas shell" }
        },
        new StrikeStats
        {
            Name = "Flare Strike", KillLabel = "Flare", Pattern = "5 flares, 70 m wide",
            Shells = 5, Radius = 35f, OneOnTheMark = true, Effect = StrikeEffect.Flare, BurstHeight = 32f,
            MinDelay = 2.5f, DelayPerMetre = 1f / 50f, Lasts = 2.4f, Cooldown = 80f,
            FallSpeed = 48f, FallAngle = 60f,
            WarnsEnemy = false, Looks = new[] { "Flare shell" }
        },
        new StrikeStats
        {
            // At a walk (4.5 m/s), for men to follow it in.
            Name = "Creeping Barrage", KillLabel = "Creeping barrage", Pattern = "20 shells, 50 x 100 m",
            Shells = 20, Lie = StrikeLie.UpToTheMark, HalfWidth = 25f, Behind = 100f, Creeps = true,
            MinDelay = 5f, DelayPerMetre = 1f / 12.5f, Lasts = 22f, Cooldown = 240f,
            Fuse = 0.5f, DirectHit = 4f, BlastRadius = 12f, MaxDamage = 220f, StructureDamage = 3000f, CraterScale = 1.8f,
            FallSpeed = 85f, FallAngle = 55f,
            WarnsEnemy = true, Looks = new[] { "Howitzer", "Heavy", "Black smoke" }
        }
    };

    // A flare of the flare strike: burns this long, and shows every enemy this
    // close to it (from up there about 32 m over the ground).
    public const float FlareSeconds = 24f;
    public const float FlareRadius = 45f;

    public static int Count => Table.Length;

    public static bool Exists(StrikeType type) => (int)type < Table.Length;

    public static StrikeStats Get(StrikeType type) => Table[Exists(type) ? (int)type : 0];

    // Each Officer has cooldowns of his own; for every one on a side after the first they are
    // this much longer, for each of them (the user's rule, in place of a limit on how many
    // there may be).
    public const float SlowerPerOfficer = 0.5f;

    public static float CooldownFactor(int officers) => 1f + SlowerPerOfficer * Math.Max(0, officers - 1);

    public static float Cooldown(StrikeType type, int officers) => Get(type).Cooldown * CooldownFactor(officers);

    // Seconds from the call to the first shell.
    public static float Delay(StrikeType type, float metres)
    {
        StrikeStats stats = Get(type);
        return stats.MinDelay + (metres > 0f ? metres * stats.DelayPerMetre : 0f);
    }

    // Metres from a spot (X to the right of the mark, Z ahead of it) to the
    // nearest ground the strike covers. 0 = in it.
    public static float DistanceTo(StrikeType type, float x, float z)
    {
        StrikeStats stats = Get(type);

        if (stats.IsCircle)
        {
            return Math.Max(0f, (float)Math.Sqrt(x * x + z * z) - stats.Radius);
        }

        float across = Math.Max(0f, Math.Abs(x) - stats.HalfWidth);
        float along = Math.Max(0f, Math.Max(-stats.Behind - z, z - stats.Beyond));
        return (float)Math.Sqrt(across * across + along * along);
    }

    // Round the edge of it, 0 to 1 the whole way, for the officer's marker.
    public static void Edge(StrikeType type, float share, out float x, out float z)
    {
        StrikeStats stats = Get(type);

        if (stats.IsCircle)
        {
            double angle = share * 2.0 * Math.PI;
            x = (float)Math.Cos(angle) * stats.Radius;
            z = (float)Math.Sin(angle) * stats.Radius;
            return;
        }

        float width = stats.HalfWidth * 2f, depth = stats.Behind + stats.Beyond;
        float at = share * 2f * (width + depth);

        if (at < width) { x = at - stats.HalfWidth; z = stats.Beyond; }
        else if (at < width + depth) { x = stats.HalfWidth; z = stats.Beyond - (at - width); }
        else if (at < 2f * width + depth) { x = stats.HalfWidth - (at - width - depth); z = -stats.Behind; }
        else { x = -stats.HalfWidth; z = at - 2f * width - depth - stats.Behind; }
    }

    // A shell with a fuse that comes down on a man himself, this close to the middle of him, kills him there and then.
    public const float FallsOnHim = 1f;

    // A shell can be seen for this long before it lands.
    public const float FlightSeconds = 3f;

    private const float Gravity = 9.81f;

    public static StrikeFlight Flight(StrikeType type, float secondsLeft)
    {
        StrikeStats stats = Get(type);
        float angle = stats.FallAngle * (float)Math.PI / 180f;
        float forward = stats.FallSpeed * (float)Math.Cos(angle);
        float down = stats.FallSpeed * (float)Math.Sin(angle);
        float left = Math.Max(0f, secondsLeft);

        return new StrikeFlight
        {
            Back = forward * left,
            Up = down * left - 0.5f * Gravity * left * left,
            Forward = forward,
            Down = down - Gravity * left
        };
    }

    // The shells in the order they land. Spread evenly over the circle (each
    // has its own share of it), but shaken and in no order.
    public static StrikeShell[] Plan(StrikeType type, int seed)
    {
        StrikeStats stats = Get(type);
        var random = new Random(seed);
        int inside = stats.InsideMost > 0 ? random.Next(stats.InsideLeast, stats.InsideMost + 1) : 0;
        var shells = new StrikeShell[stats.Shells + inside];
        int first = stats.OneOnTheMark ? 1 : 0;
        int spread = stats.Shells - first;
        float turn = Roll(random, 0f, 2f * (float)Math.PI);
        float start = Roll(random, 0f, 1f);

        // A box: an even share of its long side each, and spread over the other
        // so that two after each other are never side by side.
        for (int i = 0; i < spread && !stats.IsCircle; i++)
        {
            float share = (i + Roll(random, 0.15f, 0.85f)) / spread;
            float other = (start + i * 0.618034f) % 1f;
            float across = stats.Creeps ? other : share;
            float along = stats.Creeps ? share : other;
            shells[first + i].X = stats.HalfWidth * (2f * across - 1f);
            shells[first + i].Z = -stats.Behind + (stats.Behind + stats.Beyond) * along;
        }

        for (int i = 0; i < spread && stats.Lie == StrikeLie.Round; i++)
        {
            float out01 = (float)Math.Sqrt((i + Roll(random, 0.2f, 0.9f)) / spread);
            float angle = turn + i * 2.39996f + Roll(random, -0.35f, 0.35f);
            shells[first + i].X = stats.Radius * out01 * (float)Math.Cos(angle);
            shells[first + i].Z = stats.Radius * out01 * (float)Math.Sin(angle);
        }

        if (stats.Lie == StrikeLie.Ring)
        {
            RoughRing(random, stats, turn, shells, inside);
        }

        for (int i = shells.Length - 1; i > first && !stats.Creeps; i--)
        {
            int other = random.Next(first, i + 1);
            (shells[i], shells[other]) = (shells[other], shells[i]);
        }

        // Evenly apart, a little ragged; the first right at the start.
        for (int i = 0; i < shells.Length; i++)
        {
            shells[i].Time = i == 0 ? 0f : stats.Lasts * (i + Roll(random, -0.35f, 0.35f)) / shells.Length;
            shells[i].Look = Roll(random, 0f, 1f);
        }

        return shells;
    }

    // Bulging here and dented there, no two alike, but shut: evenly apart along
    // its outline, give or take a metre.
    private static void RoughRing(Random random, StrikeStats stats, float turn, StrikeShell[] shells, int inside)
    {
        float oval = Roll(random, 0.03f, 0.1f), bumps = Roll(random, 0.03f, 0.07f);
        float ovalAt = Roll(random, 0f, 6.283f), bumpsAt = Roll(random, 0f, 6.283f);
        float Away(double angle) => stats.Radius * (1f + oval * (float)Math.Sin(2.0 * angle + ovalAt) + bumps * (float)Math.Sin(3.0 * angle + bumpsAt));
        const int fine = 360;
        var along = new float[fine + 1];

        for (int i = 1; i <= fine; i++)
        {
            double a = (i - 1) * 2.0 * Math.PI / fine, b = i * 2.0 * Math.PI / fine;
            double x = Away(b) * Math.Cos(b) - Away(a) * Math.Cos(a), z = Away(b) * Math.Sin(b) - Away(a) * Math.Sin(a);
            along[i] = along[i - 1] + (float)Math.Sqrt(x * x + z * z);
        }

        for (int i = 0, at = 0; i < stats.Shells; i++)
        {
            float metres = along[fine] * (i + 0.5f + Roll(random, -0.07f, 0.07f)) / stats.Shells;
            while (along[at + 1] < metres) at++;
            double angle = (at + (metres - along[at]) / (along[at + 1] - along[at])) * 2.0 * Math.PI / fine;
            float away = Away(angle) + Roll(random, -1f, 1f);
            shells[i].X = away * (float)Math.Cos(angle + turn);
            shells[i].Z = away * (float)Math.Sin(angle + turn);
        }

        for (int i = 0; i < inside; i++)
        {
            // Not two in one place, and off the wall.
            for (int attempt = 0; attempt < 20; attempt++)
            {
                double angle = Roll(random, 0f, 2f * (float)Math.PI);
                float away = stats.Radius * 0.62f * (float)Math.Sqrt(Roll(random, 0f, 1f));
                float x = away * (float)Math.Cos(angle), z = away * (float)Math.Sin(angle);
                shells[stats.Shells + i].X = x;
                shells[stats.Shells + i].Z = z;
                bool free = true;

                for (int j = 0; j < i; j++)
                {
                    float dx = shells[stats.Shells + j].X - x, dz = shells[stats.Shells + j].Z - z;
                    free &= dx * dx + dz * dz > 81f;
                }

                if (free) break;
            }
        }
    }

    private static float Roll(Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
