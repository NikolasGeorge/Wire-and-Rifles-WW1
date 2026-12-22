using System.Collections.Generic;

public enum GrenadeType : byte
{
    Frag = 0,
    Smoke = 1,
    Stick = 2,
    Flare = 3,
    Incendiary = 4
}

public enum EquipmentType : byte
{
    AmmoPouch = 0,
    Bandages = 1,
    MedicalKit = 2,
    AmmoCrate = 3,
    // Obsolete: digging is now a universal melee-shovel ability (slot 3, see
    // PlayerItemSlots), not a class-selectable equipment. Value kept so old
    // saved/serialized loadouts don't shift other entries.
    TrenchShovel = 4,
    FlareGun = 5,
    Binoculars = 6,
    Wirecutters = 7, // obsolete: in no kit; value kept as above
    RepairTool = 8,
    CommandWhistle = 9,
    FieldMap = 10,
    Axe = 11,
    Toolbox = 12,
    // One more grenade of this kind (see LoadoutData.CarriedIn).
    FragGrenade = 13,
    SmokeGrenade = 14,
    StickGrenade = 15,
    IncendiaryGrenade = 16
}

// A player's chosen loadout for one class: weapon slot + grenade + two
// equipment slots. Grenade/equipment selection is only open for Assault
// (customizable loadout); every other class is locked to its identity kit.
public struct LoadoutSelection
{
    public int weaponIndex;
    public GrenadeType grenade;
    public EquipmentType equipment1;
    public EquipmentType equipment2;
    public DigTool digTool; // slot 3
}

public static class LoadoutData
{
    // Remembered per class for this play session, so re-deploying keeps your
    // choices.
    private static readonly Dictionary<PlayerClass, LoadoutSelection> saved =
        new Dictionary<PlayerClass, LoadoutSelection>();

    // Assault's selectable pools.
    public static readonly GrenadeType[] AssaultGrenadePool =
    {
        GrenadeType.Frag, GrenadeType.Smoke, GrenadeType.Stick, GrenadeType.Incendiary
    };

    public static readonly EquipmentType[] AssaultEquipmentPool =
    {
        EquipmentType.AmmoPouch, EquipmentType.Bandages, EquipmentType.Axe,
        EquipmentType.FlareGun, EquipmentType.FragGrenade,
        EquipmentType.SmokeGrenade, EquipmentType.StickGrenade,
        EquipmentType.IncendiaryGrenade
    };

    // ---- Grenades taken as equipment ----

    // Which grenade a piece of equipment is, or null.
    public static GrenadeType? GrenadeOf(EquipmentType equipment)
    {
        switch (equipment)
        {
            case EquipmentType.FragGrenade: return GrenadeType.Frag;
            case EquipmentType.SmokeGrenade: return GrenadeType.Smoke;
            case EquipmentType.StickGrenade: return GrenadeType.Stick;
            case EquipmentType.IncendiaryGrenade: return GrenadeType.Incendiary;
            default: return null;
        }
    }

    // The slot the equipment of slot 4 or 5 is really in: a grenade like the
    // ones in slot 2 goes in with them, and two alike go together in slot 5.
    public static int CarriedIn(int slot, LoadoutSelection kit)
    {
        GrenadeType? grenade = slot == 4 ? GrenadeOf(kit.equipment1) : slot == 5 ? GrenadeOf(kit.equipment2) : null;

        if (grenade == null)
        {
            return slot;
        }

        return grenade == kit.grenade ? 2 : kit.equipment1 == kit.equipment2 ? 5 : slot;
    }

    // What is thrown from a slot, or null if it holds no grenades.
    public static GrenadeType? GrenadeIn(int slot, LoadoutSelection kit)
    {
        if (slot == 2)
        {
            return kit.grenade;
        }

        return (slot == 4 || slot == 5) && CarriedIn(slot, kit) == slot ? GrenadeOf(slot == 4 ? kit.equipment1 : kit.equipment2) : null;
    }

    // How many grenades a slot holds when full. perLife: slot 2's own.
    public static int MaxGrenades(int slot, LoadoutSelection kit, int perLife)
    {
        int most = slot == 2 ? perLife : 0;
        if (GrenadeOf(kit.equipment1) != null && CarriedIn(4, kit) == slot) most++;
        if (GrenadeOf(kit.equipment2) != null && CarriedIn(5, kit) == slot) most++;
        return most;
    }

    // Slot 3: only the Engineer has a choice, a pickaxe for his shovel
    // (DigRules has what each does).
    private static readonly DigTool[] ShovelOnly = { DigTool.Shovel };
    private static readonly DigTool[] EngineerDigTools = { DigTool.Shovel, DigTool.Pickaxe };

    public static DigTool[] GetDigToolPool(PlayerClass playerClass)
    {
        return playerClass == PlayerClass.Engineer ? EngineerDigTools : ShovelOnly;
    }

    public static string GetDigToolName(DigTool tool) => tool == DigTool.Pickaxe ? "Pickaxe" : "Shovel";
    // The equipment a class may choose from for slot 4, or null when its kit
    // is fully locked.
    public static EquipmentType[] GetEquipmentPool(PlayerClass playerClass)
    {
        switch (playerClass)
        {
            case PlayerClass.Assault: return AssaultEquipmentPool;
            default: return null;
        }
    }

    public static string GetGrenadeName(GrenadeType grenade)
    {
        switch (grenade)
        {
            case GrenadeType.Smoke: return "Smoke Grenade";
            case GrenadeType.Stick: return "Stick Grenade";
            case GrenadeType.Flare: return "Flare Grenade";
            case GrenadeType.Incendiary: return "Incendiary Grenade";
            default: return "Frag Grenade";
        }
    }

    public static string GetEquipmentName(EquipmentType equipment)
    {
        switch (equipment)
        {
            case EquipmentType.Bandages: return "Bandages";
            case EquipmentType.MedicalKit: return "Medical Kit";
            case EquipmentType.AmmoCrate: return "Ammo Crate";
            case EquipmentType.TrenchShovel: return "Trench Shovel";
            case EquipmentType.FlareGun: return "Flare Gun";
            case EquipmentType.Binoculars: return "Binoculars";
            case EquipmentType.Wirecutters: return "Wirecutters";
            case EquipmentType.RepairTool: return "Repair Tool";
            case EquipmentType.CommandWhistle: return "Command Whistle";
            case EquipmentType.FieldMap: return "Field Map";
            case EquipmentType.Axe: return "Felling Axe";
            case EquipmentType.Toolbox: return "Toolbox";
            case EquipmentType.FragGrenade:
            case EquipmentType.SmokeGrenade:
            case EquipmentType.StickGrenade:
            case EquipmentType.IncendiaryGrenade: return GetGrenadeName(GrenadeOf(equipment).Value);
            default: return "Ammo Pouch";
        }
    }

    // Fixed identity loadout for each class (Assault's is just the default).
    //
    // Equipment1 is the class's slot-4 item and equipment2 its slot-5 one
    // (see PlayerItemSlots). Slot 3 is ALWAYS a digging tool regardless of
    // class, so no kit needs to carry one.
    //
    // The Axe is deliberately NOT universal: only the Engineer carries one,
    // and only Assault can choose one (it is in the pool above).
    public static LoadoutSelection GetDefault(PlayerClass playerClass)
    {
        switch (playerClass)
        {
            case PlayerClass.Medic:
                return Make(GrenadeType.Smoke, EquipmentType.MedicalKit, EquipmentType.Bandages);
            case PlayerClass.Support:
                return Make(GrenadeType.Stick, EquipmentType.AmmoCrate, EquipmentType.Bandages);
            case PlayerClass.Scout:
                return Make(GrenadeType.Flare, EquipmentType.FlareGun, EquipmentType.Binoculars);
            case PlayerClass.Engineer:
                return Make(GrenadeType.Incendiary, EquipmentType.Toolbox, EquipmentType.Axe);
            case PlayerClass.Officer:
                return Make(GrenadeType.Smoke, EquipmentType.CommandWhistle, EquipmentType.Binoculars);
            default:
                return Make(GrenadeType.Frag, EquipmentType.AmmoPouch, EquipmentType.Bandages);
        }
    }

    private static LoadoutSelection Make(GrenadeType grenade, EquipmentType equipment1, EquipmentType equipment2)
    {
        return new LoadoutSelection
        {
            weaponIndex = 0,
            grenade = grenade,
            equipment1 = equipment1,
            equipment2 = equipment2
        };
    }

    public static LoadoutSelection Get(PlayerClass playerClass)
    {
        if (saved.TryGetValue(playerClass, out LoadoutSelection selection))
        {
            return selection;
        }

        return GetDefault(playerClass);
    }

    public static void Set(PlayerClass playerClass, LoadoutSelection selection)
    {
        saved[playerClass] = selection;
    }

    // Server-side check that a requested loadout is legal for the class:
    // non-Assault classes are forced back to their identity kit; Assault
    // choices must come from the pools.
    public static LoadoutSelection Sanitize(PlayerClass playerClass, LoadoutSelection requested)
    {
        EquipmentType[] pool = GetEquipmentPool(playerClass);
        DigTool digTool = System.Array.IndexOf(GetDigToolPool(playerClass), requested.digTool) >= 0 ? requested.digTool : DigTool.Shovel;

        if (!PlayerClasses.Get(playerClass).customizableLoadout)
        {
            LoadoutSelection fixedLoadout = GetDefault(playerClass);
            fixedLoadout.weaponIndex = requested.weaponIndex;
            fixedLoadout.digTool = digTool;

            // A locked class may still swap its slot-4 item if it has a pool
            // (none does now). Everything else in the kit stays fixed.
            if (pool != null && System.Array.IndexOf(pool, requested.equipment1) >= 0)
            {
                fixedLoadout.equipment1 = requested.equipment1;
            }

            return fixedLoadout;
        }

        LoadoutSelection result = requested;
        result.digTool = digTool;

        if (System.Array.IndexOf(AssaultGrenadePool, result.grenade) < 0)
        {
            result.grenade = GrenadeType.Frag;
        }

        if (System.Array.IndexOf(AssaultEquipmentPool, result.equipment1) < 0)
        {
            result.equipment1 = EquipmentType.AmmoPouch;
        }

        if (System.Array.IndexOf(AssaultEquipmentPool, result.equipment2) < 0
            || (result.equipment2 == result.equipment1 && GrenadeOf(result.equipment2) == null))
        {
            result.equipment2 = result.equipment1 == EquipmentType.Bandages
                ? EquipmentType.AmmoPouch
                : EquipmentType.Bandages;
        }

        return result;
    }
}
