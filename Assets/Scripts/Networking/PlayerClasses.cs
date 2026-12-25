using System;

public enum PlayerClass : byte
{
    Assault = 0,
    Medic = 1,
    Support = 2,
    Scout = 3,
    Engineer = 4,
    Officer = 5
}

// Loadout entries are named placeholders until grenade/equipment systems
// exist; the strings drive the class-select UI and reserve the design:
// 1 weapon slot, 2 equipment slots, 1 grenade per class.
[Serializable]
public struct PlayerClassDefinition
{
    public string displayName;
    public string description;
    public float maxHealth;
    public int reserveAmmo;
    public float moveSpeedMultiplier;

    // Role abilities. canRevive: Medic only — revives restore full health.
    // canSpot: the Scout's flare gun and flare grenades are his whole kit.
    // buildDigMultiplier: Engineer works fortifications faster (system not
    // built yet).
    public bool canRevive;
    public bool canSpot;
    public float buildDigMultiplier;

    // Passive suppression resistance: all incoming suppression is scaled by
    // this. Every class sits at 1 (no passive); kept as a per-class hook.
    public float suppressionMultiplier;

    public string weapon;

    // Selectable primaries, both sides' (PlayerClasses.Options has a side's own); the first
    // is the default. Two that only one side each has stand next to each other, so that a
    // number means the same choice on either side.
    public WeaponId[] weaponOptions;

    public string grenade;
    public string equipmentSlot1;
    public string equipmentSlot2;

    // Assault only: may swap its grenade (LoadoutData has everybody's equipment).
    public bool customizableLoadout;
}

public static class PlayerClasses
{
    public static readonly PlayerClassDefinition[] Definitions =
    {
        new PlayerClassDefinition
        {
            displayName = "Assault",
            description = "Frontline fighter. Customizable loadout.",
            maxHealth = 100f,
            reserveAmmo = 300,
            moveSpeedMultiplier = 1f,
            canRevive = false,
            canSpot = false,
            buildDigMultiplier = 1f,
            suppressionMultiplier = 1f,
            weapon = "Bolt-Action / Semi-Auto / Shotgun / Submachine Gun",
            weaponOptions = new[] { WeaponId.LeeEnfield, WeaponId.BoltAction, WeaponId.Mondragon, WeaponId.Shotgun, WeaponId.HuntingShotgun, WeaponId.SawnOff, WeaponId.Mp18 },
            grenade = "Frag Grenade",
            equipmentSlot1 = "Ammo Pouch",
            equipmentSlot2 = "Bandages",
            customizableLoadout = true
        },
        new PlayerClassDefinition
        {
            displayName = "Medic",
            description = "The only class that can revive. Teammates can take bandages from him.",
            maxHealth = 100f,
            reserveAmmo = 300,
            moveSpeedMultiplier = 1f,
            canRevive = true,
            canSpot = false,
            buildDigMultiplier = 1f,
            suppressionMultiplier = 1f,
            weapon = "MP 18",
            weaponOptions = new[] { WeaponId.Mp18 },
            grenade = "Smoke Grenade",
            equipmentSlot1 = "Medical Kit",
            equipmentSlot2 = "Bandages",
            customizableLoadout = false
        },
        new PlayerClassDefinition
        {
            displayName = "Support",
            description = "Ammunition bearer. Teammates can take a clip from his pouch.",
            maxHealth = 100f,
            reserveAmmo = 300,
            moveSpeedMultiplier = 1f,
            canRevive = false,
            canSpot = false,
            buildDigMultiplier = 1f,
            suppressionMultiplier = 1f,
            weapon = "LMG (deployed fire)",
            weaponOptions = new[] { WeaponId.Lmg, WeaponId.Mg08, WeaponId.Bar },
            grenade = "Concussion Grenade",
            equipmentSlot1 = "Ammo Crate",
            equipmentSlot2 = "Ammo Pouch",
            customizableLoadout = false
        },
        new PlayerClassDefinition
        {
            displayName = "Scout",
            description = "Recon.",
            maxHealth = 100f,
            reserveAmmo = 300,
            moveSpeedMultiplier = 1f,
            canRevive = false,
            canSpot = true,
            buildDigMultiplier = 1f,
            suppressionMultiplier = 1f,
            weapon = "Scoped Rifle (6x)",
            weaponOptions = new[] { WeaponId.ScopedBoltAction, WeaponId.ScopedGewehr },
            grenade = "Flare Grenade",
            equipmentSlot1 = "Flare Gun",
            equipmentSlot2 = "Trench Periscope",
            customizableLoadout = false
        },
        new PlayerClassDefinition
        {
            displayName = "Engineer",
            description = "Places blueprints, builds at 2x speed. Teammates can take grenades from his satchel.",
            maxHealth = 100f,
            reserveAmmo = 300,
            moveSpeedMultiplier = 1f,
            canRevive = false,
            canSpot = false,
            buildDigMultiplier = 2f,
            suppressionMultiplier = 1f,
            weapon = "Trench Shotgun / Bolt-Action",
            weaponOptions = new[] { WeaponId.Shotgun, WeaponId.LeeEnfield, WeaponId.BoltAction },
            grenade = "Incendiary Grenade",
            equipmentSlot1 = "Toolbox",
            equipmentSlot2 = "Grenade Satchel",
            customizableLoadout = false
        },
        new PlayerClassDefinition
        {
            displayName = "Officer",
            description = "Calls in shells, smoke, gas and flares (B), marked through binoculars.",
            maxHealth = 100f,
            reserveAmmo = 300,
            moveSpeedMultiplier = 1f,
            canRevive = false,
            canSpot = false,
            buildDigMultiplier = 1f,
            suppressionMultiplier = 1f,
            weapon = "Pistol",
            weaponOptions = new[] { WeaponId.Pistol, WeaponId.M1911, WeaponId.C96 },
            grenade = "Smoke Grenade",
            equipmentSlot1 = "Command Whistle",
            equipmentSlot2 = "Binoculars",
            customizableLoadout = false
        }
    };

    public static PlayerClassDefinition Get(PlayerClass playerClass)
    {
        int index = (int)playerClass;

        if (index < 0 || index >= Definitions.Length)
        {
            return Definitions[0];
        }

        return Definitions[index];
    }

    private static readonly System.Collections.Generic.Dictionary<(PlayerClass, Team), WeaponId[]> optionsOf = new System.Collections.Generic.Dictionary<(PlayerClass, Team), WeaponId[]>();

    // What this side's men of the class choose from: the bolt actions are each side's own
    // (the user's wish; WeaponProfiles.SideOf). As many on either side, in the same order.
    public static WeaponId[] Options(PlayerClass playerClass, Team team)
    {
        if (!optionsOf.TryGetValue((playerClass, team), out WeaponId[] options))
        {
            Team other = team == Team.CentralPowers ? Team.AlliedPowers : Team.CentralPowers;
            optionsOf[(playerClass, team)] = options = Array.FindAll(Get(playerClass).weaponOptions, weapon => WeaponProfiles.SideOf(weapon) != other);
        }

        return options;
    }

    // The numbers of a gun in this class's hands: the Medic's submachine gun has fewer
    // rounds than the Assault's, or he would be an Assault who can revive.
    public static WeaponProfile Gun(PlayerClass playerClass, WeaponId weapon)
    {
        WeaponProfile gun = WeaponProfiles.Get(weapon);

        if (playerClass == PlayerClass.Medic && WeaponProfiles.IsSmg(weapon))
        {
            gun.clipSize = 20;
            gun.reserveAmmo = 60;
        }

        return gun;
    }

    // Nor has he a bayonet: no charge for the Medic.
    public static bool HasBayonet(PlayerClass playerClass, WeaponId weapon) => playerClass != PlayerClass.Medic && WeaponProfiles.HasBayonet(weapon);
}
