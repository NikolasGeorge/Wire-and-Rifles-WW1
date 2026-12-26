using System;
using System.Collections.Generic;

// Battlefield 1's numbers for our guns (the user's wish, 25 December 2026: "give all of the guns all
// of the bf1 stats"), read off the Battlefield wiki: damage and how it falls off, rounds a minute,
// magazine, reserve, reload, speed, recoil and spread; and off Sym (sym.gg) what the wiki lacks: how
// buckshot flies, how wide spread gets, the first round of a burst, the Mondragon's and MG 15's
// reloads. But for what he took back: the trench gun's 15 pellets and the sawn-off's 14, the bolt
// actions' damage is ours (one hit to the trunk downs, to 100 m, 200 with a scope), and so is what
// each part of the body counts for (WeaponProfiles.PartShare, HeadTimes). Of a gun with several
// variants it is the plain one with iron sights. WeaponProfiles.Get lays them over our own,
// which are all still there: On = false puts ours back, ElitesToo = false the elites' alone.
// No Unity dependency: unit-tested.
//
// Ours: how the sights come up, spread and kick of the
// Tankgewehr (30 degrees a shot there), and everything of the flamethrower. Bullets do not drop, and nobody has one more round in the chamber.
public sealed class Bf1Gun
{
    public WeaponFireMode Mode = WeaponFireMode.SemiAuto;
    public float Rpm;                     // 0 = as ours
    public int Rounds, Reserve;
    public float Speed;
    public int Pellets = 1;
    public float[] Falls;                 // metres, damage, metres, damage...: straight lines between

    // Degrees: up with every shot and to the left or right of it, how much more the first one
    // kicks, and how fast it comes down again once he lets go (a second).
    public float Up, Left, Right, First = 1f, Settle;

    // Degrees: from the hip and aimed, standing and walking, and the widest each of them gets; more
    // with every round, the first of a burst so many times as much, and how fast that goes again. A
    // machine gun is the other way round: its first round throws it wide, the others draw it together.
    public float HipStill, HipMoving, AimStill, AimMoving, PerShot, FirstSpread = 1f, Close;
    public float HipMax, HipMovingMax, AimMax, AimMovingMax;

    public float Fan;                     // buckshot: how far from the middle the outermost pellet may go, degrees

    // Seconds. A magazine: Empty, and Partial with rounds left in it. Loaded by hand: Before, a clip
    // of so many, Bridge from the clips to single rounds, FirstRound (0 = like the others), Round, After.
    public float Empty, Partial, Before, Clip, Bridge, FirstRound, Round, After;
    public int ClipRounds;

    public float DamageAt(float metres)
    {
        if (metres <= Falls[0])
        {
            return Falls[1];
        }

        for (int i = 2; i < Falls.Length; i += 2)
        {
            if (metres <= Falls[i])
            {
                return Falls[i - 1] + (Falls[i + 1] - Falls[i - 1]) * (metres - Falls[i - 2]) / (Falls[i] - Falls[i - 2]);
            }
        }

        return Falls[Falls.Length - 1];
    }

    // left: rounds still in it, missing: how many go in. ours: where the wiki has nothing.
    public float ReloadSeconds(int left, int missing, float ours)
    {
        if (left > 0 && Partial > 0f)
        {
            return Partial;
        }

        if (Empty > 0f && (left <= 0 || Round <= 0f))
        {
            return Empty;
        }

        if (Round <= 0f)
        {
            return ours;
        }

        int clips = ClipRounds > 0 ? missing / ClipRounds : 0, singles = missing - clips * ClipRounds;
        float seconds = Before + clips * Clip + singles * Round + After;

        if (singles > 0)
        {
            seconds += (clips > 0 ? Bridge : 0f) + (FirstRound > 0f ? FirstRound - Round : 0f);
        }

        return seconds;
    }

    // What he shoots with, in degrees. aimed: 0 from the hip to 1 over the sights; moving: AccuracyRules'
    // share; grown: what firing has added to it (Grow); bipod: a machine gun that is set up. Firing adds
    // nothing then, no wide first round either (the user's wish, and BF1's since its weapon update of 2018);
    // its best over the sights stays what it is: a bipod makes no gun pinpoint, there or here. pinned: what being shot
    // at adds (SuppressionRules).
    public float Spread(float aimed, float moving, float grown, bool bipod = false, SuppressionRules.Penalty pinned = default)
    {
        if (bipod)
        {
            return At(aimed, moving, HipStill * Bf1Guns.BipodHip, HipMoving * Bf1Guns.BipodHip, AimStill, AimMoving) + pinned.MinSpread;
        }

        float spread = At(aimed, moving, HipStill, HipMoving, AimStill, AimMoving) + pinned.MinSpread;
        return spread + Math.Max(0f, Math.Min(grown, At(aimed, moving, HipMax, HipMovingMax, AimMax, AimMovingMax) + pinned.MaxSpread - spread));
    }

    // first: of a burst.
    public float Grow(float aimed, float moving, float grown, bool first, SuppressionRules.Penalty pinned = default)
    {
        float room = At(aimed, moving, HipMax, HipMovingMax, AimMax, AimMovingMax) + pinned.MaxSpread
            - At(aimed, moving, HipStill, HipMoving, AimStill, AimMoving) - pinned.MinSpread;
        return Math.Max(0f, Math.Min(room, grown + PerShot * (1f + pinned.PerShot) * (first ? FirstSpread : 1f)));
    }

    private static float At(float aimed, float moving, float hipStill, float hipMoving, float aimStill, float aimMoving)
    {
        float hip = hipStill + (hipMoving - hipStill) * moving, sights = aimStill + (aimMoving - aimStill) * moving;
        return hip + (sights - hip) * aimed;
    }
}

public static class Bf1Guns
{
    public static bool On = true;
    public static bool ElitesToo = true;

    // Both sides' elites of a class shoot alike, whatever theirs did there (the user: "we want to avoid creating
    // asymmetric gameplay"). false = each gun its own.
    public static bool PairsAlike = true;

    // What a bipod leaves of the spread from the hip (JSLICE20's list on the Sym forum, February 2017). Of
    // the kick, up and aside alike: BoltActionRifle.deployedRecoilMultiplier, 0.25 (up it is 0.2 there; the
    // user's number).
    public const float BipodHip = 0.333f;

    // Buckshot flies in twelve parts, six within and six round them, a pellet in each, so that it is
    // spread evenly every time; more than twelve go round again. a, b: 0 to 1, by chance; right, up:
    // shares of Fan.
    public static void PelletAt(int pellet, float a, float b, out float right, out float up)
    {
        bool outer = pellet % 2 == 1;
        double turn = (sixths[pellet % 12] + a) * Math.PI / 3.0, far = Math.Sqrt((outer ? 0.5 : 0.0) + 0.5 * b);
        right = (float)(Math.Cos(turn) * far);
        up = (float)(Math.Sin(turn) * far);
    }

    private static readonly int[] sixths = { 0, 3, 2, 5, 4, 1, 1, 4, 3, 0, 5, 2 };

    // tools/Balance/bf1.js reads these lines: one name = one number.
    private static readonly Dictionary<WeaponId, Bf1Gun> guns = new Dictionary<WeaponId, Bf1Gun>
    {
        [WeaponId.Mp18] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 550f, Rounds = 32, Reserve = 96, Speed = 420f,
            Falls = new[] { 11f, 28f, 12f, 25f, 21f, 20.84f, 22f, 20f, 29f, 17.37f, 30f, 16.67f, 37f, 15f },
            Up = 0.42f, Left = 0.23f, Right = 0.23f, First = 1.8f, Settle = 8f,
            HipStill = 0.667f, HipMoving = 1.001f, AimStill = 0.3f, AimMoving = 0.5f, PerShot = 0.045f, Close = 2.7f,
            HipMax = 2f, HipMovingMax = 2.5f, AimMax = 1.2f, AimMovingMax = 1.2f, FirstSpread = 4f,
            Empty = 2.96f, Partial = 2.1f
        },
        // The Lewis gun.
        [WeaponId.Lmg] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 480f, Rounds = 47, Reserve = 94, Speed = 740f,
            Falls = new[] { 11f, 26.5f, 12f, 25f, 35f, 23f, 49f, 20.84f, 50f, 20f },
            Up = 0.25f, Left = 0.24f, Right = 0.24f, First = 1.5f, Settle = 10f,
            HipStill = 2f, HipMoving = 2.5f, AimStill = 0.21f, AimMoving = 0.79f, PerShot = -0.102f, Close = 15.3f,
            HipMax = 4.5f, HipMovingMax = 5f, AimMax = 2.5f, AimMovingMax = 3.25f, FirstSpread = -5f,
            Empty = 4.2f, Partial = 2.85f
        },
        // The MG 08/15, an elite's in Battlefield 1.
        [WeaponId.Mg08] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 430f, Rounds = 200, Reserve = 400, Speed = 870f,
            Falls = new[] { 11f, 23f, 43f, 17.5f },
            Up = 0.28f, Left = 0.35f, Right = 0.35f, First = 2.5f, Settle = 6f,
            HipStill = 0.4f, HipMoving = 0.4f, AimStill = 0.4f, AimMoving = 0.4f, PerShot = -0.45f, Close = 3.6f,
            HipMax = 4f, HipMovingMax = 4f, AimMax = 4f, AimMovingMax = 4f, FirstSpread = -6f,
            Empty = 5.8f
        },
        [WeaponId.Bar] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 600f, Rounds = 20, Reserve = 100, Speed = 820f,
            Falls = new[] { 11f, 26.5f, 12f, 25f, 35f, 23f },
            Up = 0.44f, Left = 0.208f, Right = 0.208f, First = 1.7f, Settle = 6f,
            HipStill = 2f, HipMoving = 2.75f, AimStill = 0.24f, AimMoving = 0.56f, PerShot = -0.085f, Close = 2.125f,
            HipMax = 3.75f, HipMovingMax = 4.25f, AimMax = 2f, AimMovingMax = 2.75f, FirstSpread = -5f,
            Empty = 3.2f, Partial = 2.8f
        },
        [WeaponId.Mondragon] = new Bf1Gun
        {
            Rpm = 257f, Rounds = 10, Reserve = 70, Speed = 800f,
            Falls = new[] { 40f, 40f, 80f, 35f },
            Up = 0.66f, Left = 0.27f, Right = 0.27f, Settle = 3f,
            HipStill = 2.5f, HipMoving = 3f, AimStill = 0.15f, AimMoving = 1.05f, PerShot = 0.1f, Close = 3f,
            HipMax = 3.5f, HipMovingMax = 4f, AimMax = 1.2f, AimMovingMax = 1.2f,
            Before = 1f, Clip = 1.133f, ClipRounds = 5, Bridge = 0.233f, FirstRound = 0.8f, Round = 0.567f, After = 0.567f
        },
        // The Lee-Enfield.
        [WeaponId.LeeEnfield] = new Bf1Gun
        {
            Mode = WeaponFireMode.BoltAction, Rpm = 53f, Rounds = 10, Reserve = 30, Speed = 740f,
            Falls = new[] { 100f, 100f, 101f, 80f }, // there 80, and 100 from 40 to 75 m
            Up = 2f, Left = 1f, Right = 1f, Settle = 4.5f,
            HipStill = 2.5f, HipMoving = 4f, AimStill = 0f, AimMoving = 1f, PerShot = 0f, Close = 6.7f,
            HipMax = 3.5f, HipMovingMax = 5f, AimMax = 2f, AimMovingMax = 3f,
            Before = 1.233f, Clip = 1.767f, ClipRounds = 5, Bridge = 0.4f, Round = 0.5f, After = 0.633f
        },
        // The Gewehr 98.
        [WeaponId.BoltAction] = new Bf1Gun
        {
            Mode = WeaponFireMode.BoltAction, Rpm = 50f, Rounds = 5, Reserve = 25, Speed = 880f,
            Falls = new[] { 100f, 100f, 101f, 80f }, // there 80, and 100 from 80 to 125 m
            Up = 2f, Left = 1f, Right = 1f, Settle = 4.5f,
            HipStill = 2.5f, HipMoving = 4f, AimStill = 0f, AimMoving = 1f, PerShot = 0f, Close = 10.05f,
            HipMax = 3.5f, HipMovingMax = 5f, AimMax = 2f, AimMovingMax = 3f,
            Before = 1.167f, Clip = 1.5f, ClipRounds = 5, FirstRound = 0.7f, Round = 0.5f, After = 0.8f
        },
        [WeaponId.ScopedGewehr] = new Bf1Gun
        {
            Mode = WeaponFireMode.BoltAction, Rpm = 50f, Rounds = 5, Reserve = 25, Speed = 880f,
            Falls = new[] { 200f, 100f, 201f, 80f }, // there as without the scope
            Up = 2f, Left = 1f, Right = 1f, Settle = 3f,
            HipStill = 2.5f, HipMoving = 4f, AimStill = 0f, AimMoving = 1f, PerShot = 0f, Close = 6.7f,
            HipMax = 3.5f, HipMovingMax = 5f, AimMax = 2f, AimMovingMax = 3f,
            Before = 1.167f, Clip = 1.5f, ClipRounds = 5, FirstRound = 0.7f, Round = 0.5f, After = 0.8f
        },
        // The scoped Springfield M1903.
        [WeaponId.ScopedBoltAction] = new Bf1Gun
        {
            Mode = WeaponFireMode.BoltAction, Rpm = 51f, Rounds = 5, Reserve = 25, Speed = 820f,
            Falls = new[] { 200f, 100f, 201f, 80f }, // there 80, and 100 from 100 to 150 m
            Up = 2f, Left = 1f, Right = 1f, Settle = 3f,
            HipStill = 2.5f, HipMoving = 4f, AimStill = 0f, AimMoving = 1f, PerShot = 0f, Close = 6.7f,
            HipMax = 3.5f, HipMovingMax = 5f, AimMax = 2f, AimMovingMax = 3f,
            Before = 1.233f, Clip = 1.767f, ClipRounds = 5, Bridge = 0.4f, Round = 0.5f, After = 0.7f
        },
        // The trench gun M97. There 12 pellets; 15 are ours: all of them in him are 150, and that kills
        // outright (the user: "i want meat shots to kill someone"), as the Boss's 12 x 12.5 do.
        [WeaponId.Shotgun] = new Bf1Gun
        {
            Rpm = 138f, Rounds = 5, Reserve = 30, Speed = 333f, Pellets = 15, Fan = 1.8f,
            Falls = new[] { 12f, 10f, 19f, 5f },
            Up = 7.2f, Left = 0.9f, Right = 0.9f, Settle = 4.5f,
            HipStill = 0.4f, HipMoving = 0.6f, AimStill = 0f, AimMoving = 0.4f, PerShot = 0.3f, Close = 4.5f,
            HipMax = 2f, HipMovingMax = 2f, AimMax = 2f, AimMovingMax = 2f,
            Before = 0.7f, Round = 1f, After = 0.17f
        },
        // The Boss: Battlefield 1's Model 1900, the other double-barrel.
        [WeaponId.HuntingShotgun] = new Bf1Gun
        {
            Rpm = 299f, Rounds = 2, Reserve = 32, Speed = 333f, Pellets = 12, Fan = 2.25f,
            Falls = new[] { 14f, 12.5f, 21f, 6.25f },
            Up = 8f, Left = 2f, Right = 2f, Settle = 9f,
            HipStill = 0.4f, HipMoving = 0.6f, AimStill = 0f, AimMoving = 0.4f, PerShot = 0.3f, Close = 18f,
            HipMax = 4f, HipMovingMax = 4f, AimMax = 2f, AimMovingMax = 2f,
            Empty = 2.4f, Partial = 3.2f
        },
        // There 12 pellets; 14 are ours (the user's wish: more), so that a full hit kills to 5 m and the
        // trench gun still does better from 7 m on.
        [WeaponId.SawnOff] = new Bf1Gun
        {
            Rpm = 299f, Rounds = 2, Reserve = 22, Speed = 333f, Pellets = 14, Fan = 2.7f,
            Falls = new[] { 14f, 12.5f, 21f, 6.25f },
            Up = 11f, Left = 0.8f, Right = 1.2f, Settle = 6f,
            HipStill = 0.4f, HipMoving = 0.6f, AimStill = 0f, AimMoving = 0.4f, PerShot = 0.3f, Close = 4.5f,
            HipMax = 2f, HipMovingMax = 2f, AimMax = 2f, AimMovingMax = 2f,
            Empty = 2.667f
        },
        // The P08.
        [WeaponId.Pistol] = new Bf1Gun
        {
            Rpm = 299f, Rounds = 8, Reserve = 45, Speed = 350f,
            Falls = new[] { 12.29f, 30f, 15f, 26.05f, 16f, 25f, 21f, 20.84f, 22f, 20f, 27f, 17.37f, 28f, 16.67f, 32.76f, 15f },
            Up = 1.5f, Left = 0.5f, Right = 0.5f, Settle = 5f,
            HipStill = 0.8f, HipMoving = 1.2f, AimStill = 0.4f, AimMoving = 0.5f, PerShot = 0.15f, Close = 4.5f,
            HipMax = 2f, HipMovingMax = 2f, AimMax = 1.2f, AimMovingMax = 1.2f,
            Empty = 2f, Partial = 1.35f
        },
        [WeaponId.M1911] = new Bf1Gun
        {
            Rpm = 300f, Rounds = 7, Reserve = 40, Speed = 250f,
            Falls = new[] { 6f, 35f, 9f, 34.73f, 10f, 33.34f, 15f, 26.05f, 16f, 25f, 21f, 20.84f, 22f, 20f, 27f, 17.37f, 28f, 16.67f, 32.76f, 15f },
            Up = 2.3f, Left = 0.7f, Right = 0.7f, Settle = 5f,
            HipStill = 0.8f, HipMoving = 1.2f, AimStill = 0.4f, AimMoving = 0.5f, PerShot = 0.2f, Close = 6f,
            HipMax = 2f, HipMovingMax = 2f, AimMax = 1.2f, AimMovingMax = 1.2f,
            Empty = 1.7f, Partial = 1.16f
        },
        [WeaponId.C96] = new Bf1Gun
        {
            Rpm = 300f, Rounds = 10, Reserve = 50, Speed = 440f,
            Falls = new[] { 13.66f, 28f, 15f, 26.05f, 16f, 25f, 21f, 20.84f, 22f, 20f, 27f, 17.37f, 28f, 16.67f, 32.76f, 15f },
            Up = 1.5f, Left = 0.35f, Right = 0.35f, Settle = 5f,
            HipStill = 0.8f, HipMoving = 1.2f, AimStill = 0.3f, AimMoving = 0.6f, PerShot = 0.15f, Close = 4.5f,
            HipMax = 2f, HipMovingMax = 2f, AimMax = 1.2f, AimMovingMax = 1.2f,
            Empty = 2.7f, Before = 1.3f, Round = 0.25f
        },

        // ---- The elites' ----
        // Ours. A hit anywhere to 100 m takes a man down and does not kill him at once, but for the head (the user:
        // 200 was "overkill"); further off it has to be the trunk.
        [WeaponId.TankGewehr] = new Bf1Gun
        {
            Mode = WeaponFireMode.BoltAction, Rounds = 1, Reserve = 20, Speed = 780f,
            Falls = new[] { 100f, 135f, 200f, 110f }
        },
        // The user: "the raiders need full auto". There it is a semi-auto of 257 a minute; 500 is what he once gave them,
        // and it climbs less with each shot for it (1 degree there).
        [WeaponId.Howell] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 500f, Rounds = 20, Reserve = 84, Speed = 740f,
            Falls = new[] { 46.33f, 42f, 53f, 34.73f, 54f, 33.34f, 59f, 30f },
            Up = 0.7f, Left = 0.24f, Right = 0.24f, Settle = 5.25f,
            HipStill = 2.5f, HipMoving = 3f, AimStill = 0.18f, AimMoving = 1.02f, PerShot = 0.2f, Close = 6f,
            HipMax = 3.5f, HipMovingMax = 4f, AimMax = 1.2f, AimMovingMax = 1.2f,
            Empty = 3.8f, Partial = 2.7f
        },
        [WeaponId.Automatico] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 900f, Rounds = 25, Reserve = 125, Speed = 380f,
            Falls = new[] { 6f, 23f, 11f, 20.84f, 12f, 20f, 21f, 17.37f, 22f, 16.67f, 29f, 14.89f, 30f, 14.29f, 37f, 13.5f },
            Up = 0.42f, Left = 0.4f, Right = 0.4f, First = 2.333f, Settle = 16f,
            HipStill = 1f, HipMoving = 1.5f, AimStill = 0.3f, AimMoving = 0.5f, PerShot = 0.045f, Close = 4.05f,
            HipMax = 2f, HipMovingMax = 2.5f, AimMax = 1.2f, AimMovingMax = 1.2f, FirstSpread = 6f,
            Empty = 2.8f, Partial = 2.1f
        },
        [WeaponId.Hellriegel] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 650f, Rounds = 60, Reserve = 120, Speed = 380f,
            Falls = new[] { 11f, 26.5f, 12f, 25f, 21f, 20.84f, 22f, 20f, 29f, 17.37f, 30f, 16.67f, 37f, 15f },
            Up = 0.384f, Left = 0.38f, Right = 0.38f, First = 2f, Settle = 8f,
            HipStill = 1.5f, HipMoving = 2.25f, AimStill = 0.3f, AimMoving = 0.5f, PerShot = 0.045f, Close = 2.7f,
            HipMax = 2.5f, HipMovingMax = 3.25f, AimMax = 1.5f, AimMovingMax = 2.25f, FirstSpread = 5f,
            Empty = 4.5f, Partial = 3.75f
        },
        [WeaponId.Huot] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 475f, Rounds = 25, Reserve = 104, Speed = 740f,
            Falls = new[] { 11f, 26.5f, 12f, 25f, 35f, 23f, 49f, 20.84f, 50f, 20f },
            Up = 0.28f, Left = 0.14f, Right = 0.14f, First = 1.4f, Settle = 10f,
            HipStill = 2f, HipMoving = 2.75f, AimStill = 0.18f, AimMoving = 0.82f, PerShot = -0.106f, Close = 12.75f,
            HipMax = 3.75f, HipMovingMax = 4.25f, AimMax = 2f, AimMovingMax = 2.75f, FirstSpread = -4f,
            Empty = 4.25f, Partial = 2.85f
        },
        [WeaponId.Mg15] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 500f, Rounds = 100, Reserve = 100, Speed = 870f,
            Falls = new[] { 11f, 28f, 12f, 25f, 35f, 21f },
            Up = 0.412f, Left = 0.35f, Right = 0.35f, First = 1.8f, Settle = 10f,
            HipStill = 3f, HipMoving = 3.75f, AimStill = 0.18f, AimMoving = 1.02f, PerShot = -0.099f, Close = 8.925f,
            HipMax = 5.25f, HipMovingMax = 5.75f, AimMax = 3f, AimMovingMax = 3.75f, FirstSpread = -6f,
            Empty = 4.45f
        },
        [WeaponId.Mars] = new Bf1Gun
        {
            Rpm = 199f, Rounds = 10, Reserve = 22, Speed = 530f,
            Falls = new[] { 14f, 40f, 21f, 34.73f, 22f, 33.34f, 27f, 26.05f, 28f, 25f, 30.06f, 23f },
            Up = 4f, Left = 0.8f, Right = 0.8f, Settle = 5f,
            HipStill = 0.8f, HipMoving = 1.2f, AimStill = 0.18f, AimMoving = 0.5f, PerShot = 0.2f, Close = 6f,
            HipMax = 2f, HipMovingMax = 2f, AimMax = 1.2f, AimMovingMax = 1.2f,
            Empty = 2.93f, Partial = 2.13f
        },
        // The Maschinenpistole M1912/P.16.
        [WeaponId.SteyrAuto] = new Bf1Gun
        {
            Mode = WeaponFireMode.Automatic, Rpm = 900f, Rounds = 16, Reserve = 144, Speed = 350f,
            Falls = new[] { 11f, 26.5f, 12f, 25f, 21f, 20.84f, 22f, 20f, 29f, 17.37f, 30f, 16.67f, 37f, 15f },
            Up = 0.768f, Left = 0.48f, Right = 0.48f, Settle = 8f,
            HipStill = 1f, HipMoving = 1.5f, AimStill = 0.4f, AimMoving = 0.5f, PerShot = 0.045f, Close = 2.7f,
            HipMax = 2f, HipMovingMax = 2.5f, AimMax = 1.2f, AimMovingMax = 1.2f, FirstSpread = 4f,
            Empty = 4.1f, Before = 0.967f, Clip = 1.833f, ClipRounds = 8, FirstRound = 0.52f, Round = 0.42f, After = 0.866f
        }
    };

    private static WeaponId Like(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.Sturmgewehr: return WeaponId.Howell;
            case WeaponId.SemiAutoRifle: return WeaponId.Mondragon;
            case WeaponId.Mars: return PairsAlike ? WeaponId.SteyrAuto : id; // his choice of the two
            case WeaponId.Huot: return PairsAlike ? WeaponId.Mg15 : id;
            case WeaponId.Automatico: return PairsAlike ? WeaponId.Hellriegel : id;
            default: return id;
        }
    }

    // Null = ours. The StG 44 is not in Battlefield 1: it has the Howell's, its other half; and the
    // garrison's riflemen shoot the Mondragon's rounds.
    public static Bf1Gun Of(WeaponId id)
    {
        if (!On || (!ElitesToo && WeaponProfiles.IsElite(id)))
        {
            return null;
        }

        return guns.TryGetValue(Like(id), out Bf1Gun gun) ? gun : null;
    }

    public static WeaponProfile Lay(Bf1Gun over, WeaponProfile gun)
    {
        gun.battlefield = over;
        gun.fireMode = over.Mode;
        gun.damageClose = over.Falls[1];
        gun.damageMid = over.DamageAt(50f);
        gun.damageLong = over.Falls[over.Falls.Length - 1];
        gun.clipSize = over.Rounds;
        gun.reserveAmmo = over.Reserve;
        gun.muzzleVelocity = over.Speed;
        gun.pelletsPerShot = over.Pellets;
        if (over.Fan > 0f) gun.pelletSpreadAngle = over.Fan * 2f;

        if (over.Rpm > 0f)
        {
            gun.fireInterval = 60f / over.Rpm;
            gun.useRapidFirePenalty = false;
        }

        return gun;
    }
}
