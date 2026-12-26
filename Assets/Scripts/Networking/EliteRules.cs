using System;

// The elites, after Battlefield 1's: a kit that lies in a crate on the map, and which
// one it is goes by the class of the man who takes it (the user's matching). He keeps it
// till he is dead. Every number is here. No Unity dependency: unit-tested.
public enum EliteKind : byte
{
    None = 0,
    TrenchRaider = 1, // Assault
    Sentry = 2,       // Support
    FlameTrooper = 3, // Engineer
    TankHunter = 4,   // Scout
    Infiltrator = 5,  // Officer
    FieldSurgeon = 6  // Medic: ours, Battlefield has none
}

// His gas mask, as in Battlefield 1 (the user's wish of 26 December).
public enum MaskUse : byte
{
    Own = 0,     // like everybody: a key puts it on and takes it off
    Always,      // on as he takes the kit, and it stays on, glasses and all
    AlwaysClear, // goggles and respirator of his own: gas does nothing to him and they cost him nothing
    None         // his armour leaves no room for one: gas hurts him
}

public struct EliteKit
{
    public string Name;
    public string Line;           // what he reads as he takes it

    // He stays what he is, only better (the user's rule: enhanced, not changed): his
    // grenades and equipment are his own, and so is his gun unless there is a stronger one
    // of its kind here (null = his own). It fires faster, holds more and is loaded quicker,
    // but does no more damage than anybody else's (the user's rule; the Assault's is his
    // one exception, GunDamage).
    public WeaponId? Weapon;
    public WeaponId? CentralWeapon; // the Germans' own; null = the same for both sides
    public bool GunAutomatic;     // a pistol that goes on firing
    public float GunDamage;       // of a hit close by, further off in proportion; 0 = as it is
    public float GunSpread;       // times his gun's; 0 = as it is
    public float GunInterval;     // these four times what his gun has; 0 = as it is. From shot to shot
    public float GunRounds;       // in a magazine, and in reserve
    public float GunReload;       // seconds
    public float GunSetup;        // seconds till a machine gun is steady
    public float GunView;         // degrees he sees while he aims it; 0 = as it is
    public float WorkSpeed;       // digging and building; 0 = as his class
    public float CallWait;        // till the next call-in or whistle; 0 = as his class

    public int Grenades;          // of his own kind
    public float Armour;          // of a bullet, or a blade from the front, this much does nothing (DamageRules); his health is everybody's
    public float Speed;           // times his own
    public float HeadDamage;      // of what a headshot adds, this much counts (1 = all of it, 0 = his face plate takes it)
    public MaskUse Mask;
    public bool GasProof => Mask == MaskUse.Always; // seen on him at all times
    public bool FireProof;
    public float ReviveSeconds;   // 0 = like everybody
    public bool EndlessBandages;
    public DigTool? Tool;         // in slot 3; null = what he had
}

public static class EliteRules
{
    // The crates: when the first ones come in a round, and how long after one was taken
    // the next lies there.
    public const float FirstAfter = 90f;
    public const float AgainAfter = 180f;

    // Held down, standing at it.
    public const float TakeSeconds = 1f;
    public const float Reach = 2.5f;

    // In steps of 15 (the user's), down from Battlefield 1's 83. A bolt action's round to the body: 6, 4, 3, 2 of them;
    // to the head: 2, 2, 1 (the Sentry's 6: HeadDamage).
    public const float HeavyArmour = 0.83f, MediumArmour = 0.68f, LightArmour = 0.53f, LeastArmour = 0.38f;

    // The raider's club: one blow, no revive. He digs with it as with a shovel.
    public const float ClubDamage = 160f;

    // Who was in the flames is on fire, just as from a fire grenade (the user's wish: 10 a second
    // for 5 s after it, more the longer he stays in them, BurnRules); and what the Tankgewehr does to walls.
    public const float FlameBurnPerSecond = 10f;
    public const float FlameBurnSeconds = 5f;
    public const float TankGewehrOnWalls = 6f; // as much as when it did 200 to a man

    private static float Times(float value, float by) => by > 0f ? value * by : value;

    public static WeaponId? Gun(EliteKit kit, Team team) => team == Team.CentralPowers ? kit.CentralWeapon ?? kit.Weapon : kit.Weapon;

    // His gun as he has it: the better one for an elite.
    public static WeaponProfile Arm(WeaponProfile gun, EliteKit kit)
    {
        // With Battlefield 1's numbers it is as it was there: better by itself.
        if (gun.battlefield != null)
        {
            gun.clipSize = gun.battlefield.Rounds;
            gun.reserveAmmo = gun.battlefield.Reserve;
            gun.reloadTime = Times(gun.reloadTime, kit.GunReload); // only where it has none of its own
            gun.deploySetupTime = Times(gun.deploySetupTime, kit.GunSetup);
            if (kit.GunView > 0f) gun.aimFieldOfView = kit.GunView;
            return gun;
        }

        if (kit.GunDamage > 0f)
        {
            float by = kit.GunDamage / gun.damageClose;
            gun.damageClose = kit.GunDamage;
            gun.damageMid = (float)Math.Round(gun.damageMid * by);
            gun.damageLong = (float)Math.Round(gun.damageLong * by);
        }

        gun.baseInaccuracyAngle = Times(gun.baseInaccuracyAngle, kit.GunSpread);
        gun.fireInterval = Times(gun.fireInterval, kit.GunInterval);

        // Faster, but it climbs no more in a second than the usual one.
        if (gun.fireMode == WeaponFireMode.Automatic)
        {
            gun.hipRecoilMultiplier = Times(gun.hipRecoilMultiplier, kit.GunInterval);
            gun.aimRecoilMultiplier = Times(gun.aimRecoilMultiplier, kit.GunInterval);
        }

        if (kit.GunAutomatic)
        {
            gun.fireMode = WeaponFireMode.Automatic;
            gun.useRapidFirePenalty = false;
        }

        gun.clipSize = (int)Math.Round(Times(gun.clipSize, kit.GunRounds));
        gun.reserveAmmo = (int)Math.Round(Times(gun.reserveAmmo, kit.GunRounds));
        gun.reloadTime = Times(gun.reloadTime, kit.GunReload);
        gun.deploySetupTime = Times(gun.deploySetupTime, kit.GunSetup);
        if (kit.GunView > 0f) gun.aimFieldOfView = kit.GunView;
        return gun;
    }

    public static float WorkSpeed(EliteKit kit) => Times(1f, kit.WorkSpeed);
    public static float CallWait(EliteKit kit) => Times(1f, kit.CallWait);

    public static EliteKind For(PlayerClass playerClass)
    {
        switch (playerClass)
        {
            case PlayerClass.Assault: return EliteKind.TrenchRaider;
            case PlayerClass.Support: return EliteKind.Sentry;
            case PlayerClass.Engineer: return EliteKind.FlameTrooper;
            case PlayerClass.Scout: return EliteKind.TankHunter;
            case PlayerClass.Officer: return EliteKind.Infiltrator;
            case PlayerClass.Medic: return EliteKind.FieldSurgeon;
            default: return EliteKind.None;
        }
    }

    public static EliteKit Get(EliteKind kind)
    {
        switch (kind)
        {
            // A gun of the next war made to look like one of this (the user's wish for four of
            // them; the other two have the flamethrower and the anti-tank rifle): 50 a hit
            // (his wish: two down a man), and for that 500 rounds a minute with 40 in it (his wish too: it was
            // 750 and 64), and a club for the trench.
            case EliteKind.TrenchRaider:
                return new EliteKit
                {
                    Name = "Trench Raider", Line = "A STRONGER GUN, ARMOUR AND A CLUB",
                    Weapon = WeaponId.Howell, CentralWeapon = WeaponId.Sturmgewehr, GunDamage = 50f, GunInterval = 1.2f, GunRounds = 1.25f, GunReload = 0.75f, Grenades = 3,
                    Armour = MediumArmour, Speed = 1.15f, HeadDamage = 1f, Tool = DigTool.Club
                };

            // The user's measure for all of them: a stronger gun (600 a minute, a hundred in it)
            // and armour. It scatters two and a half times as much (his wish): held at the hip it is for
            // filling a trench, not for picking off a man far away, and steadying it does not narrow that.
            case EliteKind.Sentry:
                return new EliteKit
                {
                    Name = "Sentry", Line = "A STRONGER GUN AND ARMOUR, BUT SLOW",
                    Weapon = WeaponId.Huot, CentralWeapon = WeaponId.Mg15, GunSpread = 2.5f, GunInterval = 0.75f, GunRounds = 2f, GunReload = 0.8f, GunSetup = 0.2f, Grenades = 2,
                    GunView = 66f, // held low by its handle, no sights before his eye
                    Armour = HeavyArmour, Speed = 0.8f, HeadDamage = 0f, Mask = MaskUse.None
                };

            // The engineer's fire, by the tank.
            case EliteKind.FlameTrooper:
                return new EliteKit
                {
                    Name = "Flame Trooper", Line = "BUILDS FASTER, FIRE DOES NOT HARM YOU",
                    Weapon = WeaponId.Flamethrower, Grenades = 3, WorkSpeed = 1.5f,
                    Armour = MediumArmour, Speed = 0.95f, HeadDamage = 1f, Mask = MaskUse.Always, FireProof = true
                };

            case EliteKind.TankHunter:
                return new EliteKit
                {
                    Name = "Tank Hunter", Line = "ONE HIT DOWNS, AND BREAKS WALLS",
                    Weapon = WeaponId.TankGewehr, Grenades = 3,
                    Armour = LeastArmour, Speed = 1f, HeadDamage = 1f, Mask = MaskUse.AlwaysClear
                };

            // A pistol that goes on firing, 400 a minute, with 21 in it.
            case EliteKind.Infiltrator:
                return new EliteKit
                {
                    Name = "Infiltrator", Line = "CALL-INS AND WHISTLE IN HALF THE TIME",
                    Weapon = WeaponId.Mars, CentralWeapon = WeaponId.SteyrAuto, GunAutomatic = true, GunInterval = 0.75f,
                    GunRounds = 3f, GunReload = 0.7f, Grenades = 3, CallWait = 0.5f,
                    Armour = LightArmour, Speed = 1.15f, HeadDamage = 1f // his own mask, like the Raider (the user's word; none in Battlefield 1)
                };

            // 600 rounds a minute like any submachine gun, 30 in it (the user's wish: it was 700 and 50).
            case EliteKind.FieldSurgeon:
                return new EliteKit
                {
                    Name = "Field Surgeon", Line = "BACK ON THEIR FEET IN A SECOND",
                    Weapon = WeaponId.Automatico, CentralWeapon = WeaponId.Hellriegel, GunInterval = 1f, GunRounds = 1.5f, GunReload = 0.7f, Grenades = 3,
                    Armour = LightArmour, Speed = 1.1f, HeadDamage = 1f, ReviveSeconds = 1f, EndlessBandages = true
                };

            default:
                return new EliteKit { Name = "", Line = "", Speed = 1f, HeadDamage = 1f };
        }
    }

    // What the head counts for on him: 1 = like the body.
    private static MaskUse[] masks;

    // Asked every frame.
    public static MaskUse MaskOf(EliteKind kind)
    {
        masks ??= Array.ConvertAll((EliteKind[])Enum.GetValues(typeof(EliteKind)), k => Get(k).Mask);
        return masks[(int)kind];
    }

    // Does gas do nothing to him; is one seen on his face. worn: he has put his own on.
    public static bool Masked(EliteKind kind, bool worn) => MaskOf(kind) == MaskUse.Own ? worn : MaskOf(kind) != MaskUse.None;
    public static bool MaskSeen(EliteKind kind, bool worn) => MaskOf(kind) == MaskUse.Own ? worn : MaskOf(kind) == MaskUse.Always;

    public static float HeadMultiplier(EliteKind kind, float usual) => 1f + (usual - 1f) * Get(kind).HeadDamage;

    // Seconds till the crate is there; takenAt under 0 = nobody has taken it this round.
    public static float Wait(float roundSeconds, float takenAt)
    {
        return Math.Max(0f, (takenAt < 0f ? FirstAfter : takenAt + AgainAfter) - roundSeconds);
    }

    public static bool CanTake(bool alive, EliteKind has, float distance, float wait)
    {
        return alive && has == EliteKind.None && distance <= Reach && wait <= 0f;
    }

    // The server times the hold; the message to begin may have been a little late.
    public static bool HeldLongEnough(float heldSeconds) => heldSeconds >= TakeSeconds * 0.85f;
}
