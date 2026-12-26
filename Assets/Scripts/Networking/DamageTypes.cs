using System;

// ONE TABLE FOR WHATEVER HURTS ANYTHING (the user, 25 December 2026: "damage is either weak to, resistant to, or
// neutral", "this is a gameplay foundation so we have to be sure it works everywhere"). Whatever is built and
// whoever is hit are asked the same way. An ordinary man takes everything as it is. An elite has the same health as he has,
// and Battlefield 1's armour (his word later on 26 December, with its wiki page): it takes 83% off every bullet and off
// blades from the front, 65% on the Tank Hunter. A blade from behind, a bayonet charge, fire, explosives and the
// Tankgewehr go through it as if it were not there. More health in its place, half damage in tiers, and doubles for fire were tried.
// Every method of the server that takes damage off somebody or something wants a DamageType and has no usual one, so
// that nothing new can be added without saying what it is; and DamageRulesTests goes through the whole table.
public enum DamageType : byte
{
    Bullet = 0,
    Explosive = 1,
    Axe = 2,
    Shovel = 3,    // and whatever else one strikes or stabs with: pickaxe, sword, club, bayonet
    Fire = 4,      // held on it or lying there
    Gas = 5,
    Wire = 6,
    Certain = 7,   // out of bounds, buried, gave up
    HeavyBullet = 8, // the Tankgewehr's: "heavy rounds are still ballistic", so a bullet to everything but an elite's armour
    Charge = 9       // a man running with his bayonet
}

// What it lands on.
public enum BuiltOf : byte
{
    Sandbags,
    TrenchWall, // boards with the earth behind them
    Wood,
    Wire,
    Iron,
    Man,
    Elite
}

public enum Effect : byte
{
    Neutral,
    Resistant,
    Weak,
    Armoured // elites alone, by how much: EliteKit.Armour
}

// Unit-tested.
public static class DamageRules
{
    // The user's numbers: 100% more, 50% less.
    public const float WeakTimes = 2f, ResistantTimes = 0.5f;

    // A second, of fire that lies on the ground, to what is built; what it does to men is a matter of its own (BurnRules).
    // His word is that a fire grenade takes a ladder, a fire step or duckboards with it.
    public const float GroundFireOnStructures = 100f;

    private const Effect o = Effect.Neutral, half = Effect.Resistant, TWICE = Effect.Weak, ARMOR = Effect.Armoured;

    // One row a BuiltOf, one column a DamageType, in their order.
    private static readonly Effect[,] table =
    {
        //                Bullet Explos Axe    Shovel Fire   Gas    Wire   Certain Heavy Charge
        /* Sandbags   */ { half,  o,     TWICE, o,     half,  o,     o,     o,      half, o },
        /* TrenchWall */ { half,  o,     o,     o,     TWICE, o,     o,     o,      half, o },
        /* Wood       */ { o,     o,     TWICE, o,     TWICE, o,     o,     o,      o,    o },
        /* Wire       */ { half,  o,     TWICE, o,     half,  o,     o,     o,      half, o },
        /* Iron       */ { half,  o,     o,     o,     half,  o,     o,     o,      half, o },
        /* Man        */ { o,     o,     o,     o,     o,     o,     o,     o,      o,    o },
        /* Elite      */ { ARMOR, o,     ARMOR, ARMOR, o,     o,     o,     o,      o,    o }
    };

    public static int Materials => table.GetLength(0);
    public static int Types => table.GetLength(1);

    public static Effect Of(DamageType by, BuiltOf what) => table[(int)what, (int)by];

    // Of what is built; a man is asked through OnMan.
    public static float Multiplier(DamageType by, BuiltOf what)
    {
        Effect effect = Of(by, what);
        return effect == Effect.Weak ? WeakTimes : effect == Effect.Resistant ? ResistantTimes : 1f;
    }

    // No usual one: a new piece has to say what it is of (the tests ask them all).
    public static BuiltOf MadeOf(FortificationType piece)
    {
        switch (piece)
        {
            case FortificationType.Sandbags: return BuiltOf.Sandbags;
            case FortificationType.TrenchWall:
            case FortificationType.OldTrenchWall:
            case FortificationType.Dugout: return BuiltOf.TrenchWall; // a dugout is blown up from inside or not at all: ApplyStructureDamage
            case FortificationType.FireStep:
            case FortificationType.DuckBoards:
            case FortificationType.Ladder:
            case FortificationType.MakeshiftFloor:
            case FortificationType.AmmoCrate:
            case FortificationType.MedCrate:
            case FortificationType.Toolbox: return BuiltOf.Wood;
            case FortificationType.LowWire:
            case FortificationType.HighWire: return BuiltOf.Wire;
            case FortificationType.CorrugatedRoof:
            case FortificationType.Mortar: return BuiltOf.Iron;
            default: throw new ArgumentOutOfRangeException(nameof(piece), piece, "DamageRules.MadeOf does not know it");
        }
    }

    // How much of it a man takes. behind: whoever did it stood behind him (IsBehind); that makes a difference to blades
    // alone, the armour is as good all round against bullets. A man on the ground has nothing from it any more: that
    // is for the caller, who knows how he is (PlayerNetworkHealth).
    public static float OnMan(DamageType by, EliteKind elite, bool behind)
    {
        if (elite == EliteKind.None || Of(by, BuiltOf.Elite) != Effect.Armoured || behind && IsBlade(by))
        {
            return 1f;
        }

        return 1f - EliteRules.Get(elite).Armour;
    }

    public static bool IsBlade(DamageType by) => by == DamageType.Axe || by == DamageType.Shovel;

    // He looks along (lookX, lookZ), whoever did it stands at (toX, toZ) from him: in the half at his back.
    public static bool IsBehind(float lookX, float lookZ, float toX, float toZ) => lookX * toX + lookZ * toZ < 0f;

    // His word, whatever health and armour are: a shell that comes down on a Sentry who has morphine only puts him down.
    public static bool OnlyDowns(DamageType by, EliteKind elite, bool morphine) => morphine && elite == EliteKind.Sentry && by == DamageType.Explosive;

    public static DamageType Of(WeaponId gun) => gun == WeaponId.Flamethrower ? DamageType.Fire
        : gun == WeaponId.TankGewehr ? DamageType.HeavyBullet : DamageType.Bullet;
}
