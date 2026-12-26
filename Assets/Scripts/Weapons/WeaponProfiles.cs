public enum WeaponId : byte
{
    BoltAction = 0,
    ScopedBoltAction = 1,
    SemiAutoRifle = 2,
    Shotgun = 3,
    Lmg = 4,
    Pistol = 5,
    // The other light machine guns: they shoot like the Lewis gun (Lmg), and look and
    // are loaded in their own way.
    Mg08 = 6,
    Mg42 = 7,
    // And two more pistols, the same way.
    M1911 = 8,
    C96 = 9,
    // More of each kind: a bolt action, a self-loader, a machine gun, a shotgun, and the
    // submachine guns (Mp18 has their numbers).
    K98k = 10,
    Garand = 11,
    Bar = 12,
    Mp18 = 13,
    Mp40 = 14,
    Thompson = 15,
    Stg44 = 16,
    HuntingShotgun = 17,
    // Only the elites carry these (EliteRules).
    TankGewehr = 18,
    Flamethrower = 19,
    SawnOff = 20,
    // And these: guns of the next war put together with parts of this one, a pair for each
    // of four elites, the Allies' in wood and brass, the Germans' in bare steel (the user's
    // design; SoldierAnimationSetup.EliteGuns.cs).
    Howell = 21,
    // The StG 44 in the elites' finish (the user's wish); everybody else's is the plain one.
    Sturmgewehr = 22,
    Automatico = 23,
    Hellriegel = 24,
    Huot = 25,
    Mg15 = 26,
    Mars = 27,
    SteyrAuto = 28,
    // Each side's own rifle (the user's wish): the plain bolt action and the scoped one above
    // are the Gewehr 98 of the Central Powers and the Springfield of the Allies; these are the
    // other side's of either.
    LeeEnfield = 29,
    ScopedGewehr = 30,
    // The one self-loading rifle of this war in the game (the user's wish), for either side.
    Mondragon = 31
}

public enum WeaponFireMode : byte
{
    BoltAction = 0,
    SemiAuto = 1,
    Automatic = 2
}

// Per-class primary stat blocks. Applied on top of the shared WeaponData at
// spawn (BoltActionRifle.ApplyWeaponProfile), so one rifle script drives every
// weapon. fireInterval reuses WeaponData.boltCycleTime, which the server
// already validates fire rate against. reserveAmmo is weapon-defined and
// overrides the class default.
public struct WeaponProfile
{
    public string displayName;
    public WeaponFireMode fireMode;

    // Body damage by range band. Headshots always use damageClose (headshots
    // ignore falloff) before the hitbox multiplier is applied.
    public float damageClose;
    public float damageMid;
    public float damageLong;

    // Band edges in meters: close is 0..closeRangeEnd, mid runs to
    // midRangeEnd, long is everything past that.
    public float closeRangeEnd;
    public float midRangeEnd;

    public float range;
    public float muzzleVelocity;
    public int clipSize;
    public int reserveAmmo;
    public float fireInterval;
    public float reloadTime;

    // Tube-fed reload: reloadTime is per shell, loaded one at a time.
    public bool shellByShellReload;

    public float baseInaccuracyAngle;
    public float movingInaccuracyPenalty;
    public float hipInaccuracyPenalty;    // more while he does not aim, gone as he does
    public float airborneInaccuracyPenalty;
    public float aimingInaccuracyMultiplier;
    public float aimAccuracyBuildTime;
    public float aimMoveSpeedMultiplier;

    public float hipFieldOfView;
    public float aimFieldOfView;

    public int pelletsPerShot;
    public float pelletSpreadAngle;

    public bool requiresDeploySetup;
    public float deploySetupTime;
    public bool useRapidFirePenalty;

    // Scales how hard this weapon's near-misses suppress, on top of the
    // damage weighting. Left unset (0) it is treated as 1.
    public float suppressionMultiplier;

    public float hipRecoilMultiplier;
    public float aimRecoilMultiplier;
    public float cameraPitchKick;
    public float cameraYawRandom;

    // Handling. Left unset (0) the Player prefab's value is kept.
    public float weaponPoseMoveSpeed;     // hip <-> sprint pose
    public float recoilPositionRecovery;
    public float recoilRotationRecovery;

    // Battlefield 1's numbers for it (Bf1Guns), which go before those above; null = none.
    public Bf1Gun battlefield;
}

public static class WeaponProfiles
{
    // Metres a round flies: from one end of the map to the other (about 510)
    // and then some. Damage falls off by the bands, never to nothing.
    public const float BulletRange = 700f;

    // Buckshot does not carry like a bullet.
    public const float BuckshotRange = 250f;

    // As far as the Flame Trooper reaches.
    public const float FlameRange = 15f;

    // When an automatic gun may fire again. What a shot came late, because it had to wait for
    // a frame, is taken off the wait for the next: the rate is the gun's, not the computer's
    // (at 60 frames a second 600 rounds a minute used to be 477). due: what this said last.
    public static float NextShotAt(float due, float now, float frame, float interval)
    {
        return System.Math.Max(due, now - System.Math.Min(frame, interval * 0.5f)) + interval;
    }

    // Every gun of a kind shoots the same for now (the user's wish) and is a matter of
    // taste: this is the one whose numbers it has.
    public static WeaponId KindOf(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.Mg08:
            case WeaponId.Mg42:
            case WeaponId.Huot:
            case WeaponId.Mg15:
            case WeaponId.Bar: return WeaponId.Lmg;
            case WeaponId.M1911:
            case WeaponId.Mars:
            case WeaponId.SteyrAuto:
            case WeaponId.C96: return WeaponId.Pistol;
            case WeaponId.LeeEnfield:
            case WeaponId.K98k: return WeaponId.BoltAction;
            case WeaponId.ScopedGewehr: return WeaponId.ScopedBoltAction;
            case WeaponId.Mondragon:
            case WeaponId.Garand: return WeaponId.SemiAutoRifle;
            case WeaponId.HuntingShotgun: return WeaponId.Shotgun;
            case WeaponId.Mp40:
            case WeaponId.Thompson:
            case WeaponId.Howell:
            case WeaponId.Sturmgewehr:
            case WeaponId.Automatico:
            case WeaponId.Hellriegel:
            case WeaponId.Stg44: return WeaponId.Mp18;
            default: return id;
        }
    }

    public static bool IsLmg(WeaponId id) => KindOf(id) == WeaponId.Lmg;
    public static bool IsPistol(WeaponId id) => KindOf(id) == WeaponId.Pistol;
    public static bool IsShotgun(WeaponId id) => KindOf(id) == WeaponId.Shotgun || id == WeaponId.SawnOff;
    // Held down, the second barrel goes off with the first (BoltActionRifle).
    public static bool HasTwoBarrels(WeaponId id) => id == WeaponId.HuntingShotgun || id == WeaponId.SawnOff;

    public static bool IsElite(WeaponId id) => id >= WeaponId.TankGewehr && id <= WeaponId.SteyrAuto;
    // A silencer on it (the elite Officers', the user's wish): no flash, and hardly to be heard
    // across the front (SilencedVolume, WeaponSounds).
    public static bool IsSilenced(WeaponId id) => id == WeaponId.Mars || id == WeaponId.SteyrAuto;
    public const float SilencedVolume = 0.32f;

    // Metres a second at a walk (Player prefab). Walking while he aims is written as metres a second of it
    // (the user, 25 December 2026): pistols 2.5, shotguns and submachine guns 2.3, rifles 2, scoped 1.8,
    // machine guns and the Tankgewehr 1.6.
    public const float Walk = 3.5f;

    // What each part of him counts for (the user's table, 25 December 2026): bolt actions lose a
    // quarter on limbs, the rest hardly anything; buckshot is the same wherever
    // it lands, but for a little more on the head. Everything else counts a head twice.
    // The flamethrower is as it was.
    public const float BoltActionBelly = 1f; // was 0.85 for an hour: one hit to the trunk is to down him (his wish)
    public const float OtherLimbs = 0.9f;
    public const float BuckshotLimbs = 1f;
    public const float BuckshotHead = 2.5f; // each pellet: at 1.25 the chest was always the better mark (the user's wish)

    public static float LimbShare(WeaponId id)
    {
        switch (KindOf(id))
        {
            case WeaponId.BoltAction:
            case WeaponId.ScopedBoltAction:
            case WeaponId.TankGewehr:
            case WeaponId.Flamethrower: return HitboxRules.LimbDamage;
            default: return IsShotgun(id) ? BuckshotLimbs : OtherLimbs;
        }
    }

    public static float HeadTimes(WeaponId id, float usual) => IsShotgun(id) ? BuckshotHead : usual;

    // Anything but the head.
    public static float PartShare(WeaponId id, BodyPart part)
    {
        if (part == BodyPart.Belly)
        {
            WeaponId kind = KindOf(id);
            return kind == WeaponId.BoltAction || kind == WeaponId.ScopedBoltAction || kind == WeaponId.TankGewehr ? BoltActionBelly : 1f;
        }

        return part == BodyPart.Limb ? LimbShare(id) : 1f;
    }

    // To the body, at a distance.
    public static float DamageAt(WeaponProfile gun, float metres)
    {
        if (gun.battlefield != null)
        {
            return gun.battlefield.DamageAt(metres);
        }

        return metres <= gun.closeRangeEnd ? gun.damageClose : metres <= gun.midRangeEnd ? gun.damageMid : gun.damageLong;
    }

    public static bool IsScoped(WeaponId id) => KindOf(id) == WeaponId.ScopedBoltAction;

    // The one side that carries it; Neutral = either.
    public static Team SideOf(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.LeeEnfield:
            case WeaponId.ScopedBoltAction: return Team.AlliedPowers;
            case WeaponId.BoltAction:
            case WeaponId.ScopedGewehr: return Team.CentralPowers;
            default: return Team.Neutral;
        }
    }
    public static bool IsSmg(WeaponId id) => KindOf(id) == WeaponId.Mp18;

    // On every two-handed gun but the Support's machine guns (the user's wish), always.
    // Of the elites' guns those that are a submachine gun's kind and the flamethrower; none on the sawn-off.
    public static bool HasBayonet(WeaponId id) => !IsPistol(id) && !IsLmg(id) && (!IsElite(id) || IsSmg(id) || id == WeaponId.Flamethrower);

    private static string NameOf(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.Mg08: return "MG 08/15";
            case WeaponId.Mg42: return "MG 42";
            case WeaponId.Bar: return "BAR M1918";
            case WeaponId.LeeEnfield: return "Lee-Enfield Mk III";
            case WeaponId.ScopedGewehr: return "Gewehr 98 (6x)";
            case WeaponId.M1911: return "M1911";
            case WeaponId.C96: return "Mauser C96";
            case WeaponId.K98k: return "Karabiner 98k";
            case WeaponId.Garand: return "M1 Garand";
            case WeaponId.Mondragon: return "Mondragón M1908";
            case WeaponId.HuntingShotgun: return "Boss Over-Under";
            case WeaponId.Mp40: return "MP 40";
            case WeaponId.Thompson: return "Thompson";
            case WeaponId.Howell: return "Howell Automatic";
            case WeaponId.Sturmgewehr: return "Sturmgewehr 44";
            case WeaponId.Automatico: return "Automatico M1918";
            case WeaponId.Hellriegel: return "Hellriegel 1915";
            case WeaponId.Huot: return "Huot Automatic";
            case WeaponId.Mg15: return "MG 15 n.A.";
            case WeaponId.Mars: return "Mars Automatic";
            case WeaponId.SteyrAuto: return "Steyr M1912/P16";
            default: return "StG 44";
        }
    }

    public static WeaponProfile Get(WeaponId id) => Bf1Guns.Of(id) is Bf1Gun gun ? Bf1Guns.Lay(gun, Ours(id)) : Ours(id);

    // Our own numbers.
    private static WeaponProfile Ours(WeaponId id)
    {
        if (KindOf(id) != id)
        {
            WeaponProfile same = Ours(KindOf(id));
            same.displayName = NameOf(id);
            return same;
        }

        switch (id)
        {
            case WeaponId.Mp18:
                return new WeaponProfile
                {
                    displayName = "MP 18",
                    fireMode = WeaponFireMode.Automatic,
                    // For the trench: four hits down a man close by (0.3 s), six at mid
                    // range, and little is left of it far off.
                    damageClose = 26f,
                    damageMid = 18f,
                    damageLong = 11f,
                    closeRangeEnd = 20f,
                    midRangeEnd = 45f,
                    range = BulletRange,
                    muzzleVelocity = 380f,
                    clipSize = 32,
                    reserveAmmo = 96,
                    // 600 a minute, on every computer: faster than a machine gun (the user's wish).
                    fireInterval = 0.1f,
                    reloadTime = 2.8f,
                    baseInaccuracyAngle = 1.5f,
                    movingInaccuracyPenalty = 0.8f,
                    airborneInaccuracyPenalty = 3f,
                    aimingInaccuracyMultiplier = 0.5f,
                    aimAccuracyBuildTime = 0.2f,
                    aimMoveSpeedMultiplier = 2.3f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 60f,
                    pelletsPerShot = 1,
                    useRapidFirePenalty = false,
                    // It climbs a little less than a machine gun that is not set up (the
                    // user's wish): 15% less in a second, 36% less with each shot.
                    hipRecoilMultiplier = 1.02f,
                    aimRecoilMultiplier = 0.64f,
                    cameraPitchKick = 2.4f,
                    cameraYawRandom = 0.4f
                };

            // The Tank Hunter's: kills wherever it hits, one round at a time, and only
            // to be fired well from a rest (hold aim in place).
            case WeaponId.TankGewehr:
                return new WeaponProfile
                {
                    displayName = "Tankgewehr M1918",
                    fireMode = WeaponFireMode.BoltAction,
                    damageClose = 135f,
                    damageMid = 125f,
                    damageLong = 110f,
                    closeRangeEnd = 100f,
                    midRangeEnd = 200f,
                    range = BulletRange,
                    muzzleVelocity = 785f,
                    clipSize = 1,
                    reserveAmmo = 20,
                    fireInterval = 1.8f,
                    reloadTime = 2.6f,
                    baseInaccuracyAngle = 3f,
                    movingInaccuracyPenalty = 5f,
                    // One round downs whoever it hits, but for the biggest elites: it is to be aimed (the user's
                    // wish). 6 degrees standing, 11 at a walk; it was 3 and 8.
                    hipInaccuracyPenalty = 3f,
                    airborneInaccuracyPenalty = 8f,
                    // Through its telescope (the user's wish): the sniper's zoom, and nearly
                    // as true.
                    aimingInaccuracyMultiplier = 0.015f,
                    aimAccuracyBuildTime = 0.5f,
                    aimMoveSpeedMultiplier = 1.6f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 3f,
                    weaponPoseMoveSpeed = 5f,
                    pelletsPerShot = 1,
                    useRapidFirePenalty = false,
                    suppressionMultiplier = 4f,
                    // Its muzzle hardly climbs (the user's wish: it has to be loaded after every
                    // shot as it is); it was 7.
                    hipRecoilMultiplier = 3f,
                    aimRecoilMultiplier = 1.6f,
                    cameraPitchKick = 1.4f,
                    cameraYawRandom = 0.8f
                };

            // The Flame Trooper's: short, wide, and everything in it burns.
            case WeaponId.Flamethrower:
                return new WeaponProfile
                {
                    displayName = "Wex Flamethrower",
                    fireMode = WeaponFireMode.Automatic,
                    // Of each of the eight tongues of a tick, 8.7 ticks a second (what 0.1 came
                    // to while every one of them waited for a frame). Down in 0.4 s at 5 m, in
                    // one at 10: a little more than it was, the most of it far off (the user's wish).
                    damageClose = 6f,
                    damageMid = 5.5f,
                    damageLong = 5f,
                    closeRangeEnd = 8f,
                    midRangeEnd = 12f,
                    range = FlameRange,
                    muzzleVelocity = 30f,
                    clipSize = 100,
                    reserveAmmo = 200,
                    fireInterval = 0.115f,
                    reloadTime = 4f,
                    baseInaccuracyAngle = 4f,
                    movingInaccuracyPenalty = 1f,
                    airborneInaccuracyPenalty = 3f,
                    aimingInaccuracyMultiplier = 0.7f,
                    aimAccuracyBuildTime = 0.2f,
                    aimMoveSpeedMultiplier = 2f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 70f,
                    pelletsPerShot = 8,
                    // FlameRules.EndRadius at its far end; and it pins like nothing else (the user's wish).
                    pelletSpreadAngle = 15f,
                    useRapidFirePenalty = false,
                    suppressionMultiplier = 16f,
                    hipRecoilMultiplier = 0.15f,
                    aimRecoilMultiplier = 0.1f,
                    cameraPitchKick = 0.1f,
                    cameraYawRandom = 0.1f
                };

            // The Assault's: two barrels, close by or not at all. To about 7 m it kills
            // outright where the pump only downs; past 10 m the pump is far better.
            case WeaponId.SawnOff:
                return new WeaponProfile
                {
                    displayName = "Greener Sawn-Off",
                    fireMode = WeaponFireMode.SemiAuto,
                    damageClose = 14f,
                    damageMid = 6f,
                    damageLong = 3f,
                    closeRangeEnd = 7f,
                    midRangeEnd = 16f,
                    range = BuckshotRange,
                    muzzleVelocity = 380f,
                    clipSize = 2,
                    reserveAmmo = 24,
                    fireInterval = 0.35f,
                    reloadTime = 0.7f,
                    shellByShellReload = true,
                    baseInaccuracyAngle = 3f,
                    movingInaccuracyPenalty = 0.6f,
                    airborneInaccuracyPenalty = 4f,
                    aimingInaccuracyMultiplier = 0.8f,
                    aimAccuracyBuildTime = 0.15f,
                    aimMoveSpeedMultiplier = 2.3f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 70f,
                    pelletsPerShot = 15,
                    pelletSpreadAngle = 8f,
                    useRapidFirePenalty = false,
                    hipRecoilMultiplier = 1.3f,
                    aimRecoilMultiplier = 1.1f,
                    cameraPitchKick = 5.5f,
                    cameraYawRandom = 0.9f
                };

            case WeaponId.ScopedBoltAction:
                return new WeaponProfile
                {
                    displayName = "Springfield M1903 (6x)",
                    fireMode = WeaponFireMode.BoltAction,
                    damageClose = 100f,
                    damageMid = 100f,
                    damageLong = 80f,
                    closeRangeEnd = 100f,
                    midRangeEnd = 200f,
                    range = BulletRange,
                    muzzleVelocity = 750f,
                    clipSize = 5,
                    reserveAmmo = 30,
                    fireInterval = 1.5f,
                    reloadTime = 3f,
                    baseInaccuracyAngle = 0.15f,
                    movingInaccuracyPenalty = 1.5f,
                    hipInaccuracyPenalty = 0.85f,
                    airborneInaccuracyPenalty = 5f,
                    aimingInaccuracyMultiplier = 0.2f,
                    aimAccuracyBuildTime = 0.35f,
                    aimMoveSpeedMultiplier = 1.8f / Walk,
                    hipFieldOfView = 80f,
                    // Tuned in game: the scope view (ScopeView) shows
                    // below 4.2.
                    aimFieldOfView = 3f,
                    pelletsPerShot = 1,
                    useRapidFirePenalty = true,
                    suppressionMultiplier = 5f,
                    hipRecoilMultiplier = 2f,
                    aimRecoilMultiplier = 0.5f,
                    cameraPitchKick = 3.6f,
                    cameraYawRandom = 0.35f,
                    // Heavy and slow to settle.
                    weaponPoseMoveSpeed = 5f,
                    recoilPositionRecovery = 7f,
                    recoilRotationRecovery = 8f
                };

            case WeaponId.SemiAutoRifle:
                return new WeaponProfile
                {
                    displayName = "M1 Carbine",
                    fireMode = WeaponFireMode.SemiAuto,
                    // The one for between: two hits, or one to the head, down him
                    // as far as 100 m, three beyond. Down, not dead: it used to
                    // kill outright with two (75), sooner than any other gun, and
                    // left nobody to revive.
                    damageClose = 60f,
                    damageMid = 50f,
                    damageLong = 40f,
                    closeRangeEnd = 50f,
                    midRangeEnd = 100f,
                    range = BulletRange,
                    muzzleVelocity = 650f,
                    clipSize = 10,
                    reserveAmmo = 30,
                    fireInterval = 0.35f,
                    reloadTime = 2.7f,
                    baseInaccuracyAngle = 0.45f,
                    movingInaccuracyPenalty = 1f,
                    airborneInaccuracyPenalty = 3.5f,
                    aimingInaccuracyMultiplier = 0.4f,
                    aimAccuracyBuildTime = 0.2f,
                    aimMoveSpeedMultiplier = 2f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 50f,
                    pelletsPerShot = 1,
                    useRapidFirePenalty = true,
                    // Two of them in the open pin a man, one does not (SuppressionRules).
                    suppressionMultiplier = 1.25f,
                    hipRecoilMultiplier = 1f,
                    aimRecoilMultiplier = 0.8f,
                    cameraPitchKick = 2f,
                    cameraYawRandom = 0.3f
                };

            case WeaponId.Shotgun:
                return new WeaponProfile
                {
                    displayName = "Winchester M1897",
                    fireMode = WeaponFireMode.SemiAuto,
                    // Per pellet: 15 pellets, all landing close = 150 = full
                    // kill; 10 pellets close = 100 = down.
                    damageClose = 10f,
                    damageMid = 8f,
                    damageLong = 6f,
                    closeRangeEnd = 20f,
                    midRangeEnd = 40f,
                    range = BuckshotRange,
                    muzzleVelocity = 400f,
                    clipSize = 5,
                    reserveAmmo = 25,
                    // Time between shots.
                    fireInterval = 0.8f,
                    // Per shell.
                    reloadTime = 0.55f,
                    shellByShellReload = true,
                    // One shot downs a man as far as about 12 m, two at 20: tighter
                    // than it was (3.5 and 5), when a submachine gun beat it from 8 m on.
                    baseInaccuracyAngle = 1.6f,
                    movingInaccuracyPenalty = 1f,
                    airborneInaccuracyPenalty = 5f,
                    aimingInaccuracyMultiplier = 0.75f,
                    aimAccuracyBuildTime = 0.15f,
                    aimMoveSpeedMultiplier = 2.3f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 70f,
                    pelletsPerShot = 15,
                    pelletSpreadAngle = 4f,
                    useRapidFirePenalty = false,
                    hipRecoilMultiplier = 1f,
                    aimRecoilMultiplier = 0.9f,
                    cameraPitchKick = 4.5f,
                    cameraYawRandom = 0.6f
                };

            case WeaponId.Lmg:
                return new WeaponProfile
                {
                    displayName = "Lewis Gun",
                    fireMode = WeaponFireMode.Automatic,
                    // Low per-shot damage: the LMG's value is volume of fire
                    // and the suppression it creates, not raw lethality. Four hits
                    // to a man as far as 100 m: close by slower than a submachine
                    // gun (with 35 three were enough, and it was the quicker one).
                    damageClose = 30f,
                    damageMid = 28f,
                    damageLong = 21f,
                    closeRangeEnd = 50f,
                    midRangeEnd = 100f,
                    range = BulletRange,
                    muzzleVelocity = 650f,
                    clipSize = 50,
                    reserveAmmo = 100,
                    // 450 a minute, what 0.12 came to while every shot waited for a frame.
                    fireInterval = 0.1333f,
                    reloadTime = 5f,
                    // Fires undeployed with heavy recoil and wide spread;
                    // deploying (hold aim while still) shrinks both.
                    baseInaccuracyAngle = 2.2f,
                    movingInaccuracyPenalty = 4f,
                    airborneInaccuracyPenalty = 8f,
                    aimingInaccuracyMultiplier = 0.5f,
                    aimAccuracyBuildTime = 0.35f,
                    aimMoveSpeedMultiplier = 1.6f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 55f,
                    pelletsPerShot = 1,
                    requiresDeploySetup = true,
                    deploySetupTime = 1.5f,
                    useRapidFirePenalty = false,
                    // About a second of steady fire past a man pins him (the user). With Battlefield 1's damage,
                    // 20 to 28 a round, it had come to a fourteenth of that.
                    suppressionMultiplier = 3f,
                    hipRecoilMultiplier = 1.6f,
                    aimRecoilMultiplier = 1f,
                    cameraPitchKick = 2.4f,
                    cameraYawRandom = 0.4f
                };

            case WeaponId.Pistol:
                return new WeaponProfile
                {
                    displayName = "Luger P08",
                    fireMode = WeaponFireMode.SemiAuto,
                    // 3-shot down close, 4-shot mid, 5-shot long.
                    damageClose = 40f,
                    damageMid = 32f,
                    damageLong = 24f,
                    closeRangeEnd = 25f,
                    midRangeEnd = 50f,
                    range = BulletRange,
                    muzzleVelocity = 300f,
                    clipSize = 7,
                    reserveAmmo = 28,
                    // 300 a minute: an officer has nothing else.
                    fireInterval = 0.2f,
                    reloadTime = 2f,
                    baseInaccuracyAngle = 0.8f,
                    movingInaccuracyPenalty = 0.6f,
                    airborneInaccuracyPenalty = 2.5f,
                    aimingInaccuracyMultiplier = 0.5f,
                    aimAccuracyBuildTime = 0.15f,
                    aimMoveSpeedMultiplier = 2.5f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 65f,
                    pelletsPerShot = 1,
                    useRapidFirePenalty = true,
                    hipRecoilMultiplier = 1f,
                    aimRecoilMultiplier = 0.8f,
                    cameraPitchKick = 1.5f,
                    cameraYawRandom = 0.4f
                };

            default:
                return new WeaponProfile
                {
                    displayName = "Gewehr 98",
                    fireMode = WeaponFireMode.BoltAction,
                    // From the hip 2.5 degrees at a walk, like the scoped ones: it is to be aimed.
                    // 1-shot down through 100m; 80 past that (no down on a
                    // fresh target). Headshots ignore falloff.
                    damageClose = 100f,
                    damageMid = 100f,
                    damageLong = 80f,
                    closeRangeEnd = 50f,
                    midRangeEnd = 100f,
                    range = BulletRange,
                    muzzleVelocity = 700f,
                    clipSize = 5,
                    reserveAmmo = 30,
                    fireInterval = 1.2f,
                    reloadTime = 2.5f,
                    baseInaccuracyAngle = 0.25f,
                    movingInaccuracyPenalty = 0.75f,
                    hipInaccuracyPenalty = 1.5f,
                    airborneInaccuracyPenalty = 3f,
                    aimingInaccuracyMultiplier = 0.35f,
                    aimAccuracyBuildTime = 0.2f,
                    aimMoveSpeedMultiplier = 2f / Walk,
                    hipFieldOfView = 80f,
                    aimFieldOfView = 30f,
                    pelletsPerShot = 1,
                    useRapidFirePenalty = true,
                    // Two of them in the open pin a man, one does not (SuppressionRules).
                    suppressionMultiplier = 1.5f,
                    hipRecoilMultiplier = 1f,
                    aimRecoilMultiplier = 0.75f,
                    cameraPitchKick = 3.3f,
                    cameraYawRandom = 0.35f
                };
        }
    }
}
