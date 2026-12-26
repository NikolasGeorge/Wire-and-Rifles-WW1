using System.Collections.Generic;

public enum GrenadeType : byte
{
    Frag = 0,
    Smoke = 1,
    Stick = 2,
    Flare = 3,
    Incendiary = 4,
    Bundle = 5, // the Engineer's other choice (BundleRules)
    Gas = 6 // the Medic's other choice (GasRules.Grenade)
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
    IncendiaryGrenade = 16,
    Morphine = 17,
    Periscope = 18,
    GrenadeSatchel = 19,
    Mortar = 20 // the Support's (MortarRules)
}

// A player's chosen loadout for one class: weapon slot + grenade + two
// equipment slots. The grenade is a choice for the Assault, the Engineer and the Medic (GetGrenadePool);
// everybody picks his two pieces of equipment from his class's pool, and there is no
// third slot: everything competes for the two (the user's rule).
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

    // The Assault's grenades.
    public static readonly GrenadeType[] AssaultGrenadePool =
    {
        GrenadeType.Frag, GrenadeType.Smoke, GrenadeType.Stick, GrenadeType.Incendiary
    };

    private static readonly GrenadeType[] EngineerGrenadePool = { GrenadeType.Incendiary, GrenadeType.Bundle };
    private static readonly GrenadeType[] MedicGrenadePool = { GrenadeType.Smoke, GrenadeType.Gas };

    // What a class picks its slot 2 from; the others have the one they have.
    public static GrenadeType[] GetGrenadePool(PlayerClass playerClass) => playerClass == PlayerClass.Assault ? AssaultGrenadePool
        : playerClass == PlayerClass.Engineer ? EngineerGrenadePool : playerClass == PlayerClass.Medic ? MedicGrenadePool : new[] { GetDefault(playerClass).grenade };

    // What each class picks its two from; a pool of two is no choice at all.
    private static readonly EquipmentType[][] EquipmentPools =
    {
        new[] { EquipmentType.AmmoPouch, EquipmentType.Bandages, EquipmentType.Axe, EquipmentType.FlareGun, EquipmentType.FragGrenade,
            EquipmentType.SmokeGrenade, EquipmentType.StickGrenade, EquipmentType.IncendiaryGrenade },
        new[] { EquipmentType.MedicalKit, EquipmentType.Bandages, EquipmentType.Morphine },
        new[] { EquipmentType.AmmoCrate, EquipmentType.AmmoPouch, EquipmentType.Bandages, EquipmentType.Mortar },
        new[] { EquipmentType.FlareGun, EquipmentType.Periscope },
        new[] { EquipmentType.Toolbox, EquipmentType.GrenadeSatchel, EquipmentType.Axe },
        new[] { EquipmentType.CommandWhistle, EquipmentType.Binoculars }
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
        int most = slot != 2 ? 0 : kit.grenade == GrenadeType.Bundle ? BundleRules.Carried(perLife) : perLife;
        if (GrenadeOf(kit.equipment1) != null && CarriedIn(4, kit) == slot) most++;
        if (GrenadeOf(kit.equipment2) != null && CarriedIn(5, kit) == slot) most++;
        return most;
    }

    // Slot 3: the Engineer may have a pickaxe for his shovel, the Officer has a sword and
    // nothing else (the user's wish; DigRules has what each does).
    private static readonly DigTool[] ShovelOnly = { DigTool.Shovel };
    private static readonly DigTool[] EngineerDigTools = { DigTool.Shovel, DigTool.Pickaxe };
    private static readonly DigTool[] OfficerDigTools = { DigTool.Sword };

    public static DigTool[] GetDigToolPool(PlayerClass playerClass)
    {
        return playerClass == PlayerClass.Engineer ? EngineerDigTools : playerClass == PlayerClass.Officer ? OfficerDigTools : ShovelOnly;
    }

    public static string GetDigToolName(DigTool tool) => tool == DigTool.Sword ? "Sword" : tool == DigTool.Club ? "Raider Club" : tool == DigTool.Pickaxe ? "Pickaxe" : "Shovel";

    // What his teammates can take from him, walking up to him and pressing Interact
    // (FieldKitRules, PlayerNetworkSetup.Share.cs): a Medic's bandages, a Support's ammunition,
    // an Engineer's grenades, if he has it with him. Null = nothing.
    public static EquipmentType? Offers(PlayerClass playerClass, LoadoutSelection kit)
    {
        EquipmentType? what = playerClass == PlayerClass.Medic ? EquipmentType.Bandages : playerClass == PlayerClass.Support ? EquipmentType.AmmoPouch
            : playerClass == PlayerClass.Engineer ? EquipmentType.GrenadeSatchel : (EquipmentType?)null;
        return kit.equipment1 == what || kit.equipment2 == what ? what : null;
    }

    // What a class picks its two pieces of equipment (slots 4 and 5) from.
    public static EquipmentType[] GetEquipmentPool(PlayerClass playerClass) => EquipmentPools[(int)playerClass < EquipmentPools.Length ? (int)playerClass : 0];

    public static string GetGrenadeName(GrenadeType grenade)
    {
        switch (grenade)
        {
            case GrenadeType.Smoke: return "Smoke Grenade";
            case GrenadeType.Stick: return "Concussion Grenade";
            case GrenadeType.Flare: return "Flare Grenade";
            case GrenadeType.Incendiary: return "Incendiary Grenade";
            case GrenadeType.Bundle: return "Bundle Grenade";
            case GrenadeType.Gas: return "Gas Grenade";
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
            case EquipmentType.Morphine: return "Morphine";
            case EquipmentType.Periscope: return "Trench Periscope";
            case EquipmentType.FieldMap: return "Field Map";
            case EquipmentType.Axe: return "Felling Axe";
            case EquipmentType.Toolbox: return "Toolbox";
            case EquipmentType.GrenadeSatchel: return "Grenade Satchel";
            case EquipmentType.Mortar: return "Trench Mortar";
            case EquipmentType.FragGrenade:
            case EquipmentType.SmokeGrenade:
            case EquipmentType.StickGrenade:
            case EquipmentType.IncendiaryGrenade: return GetGrenadeName(GrenadeOf(equipment).Value);
            default: return "Ammo Pouch";
        }
    }

    // What a class has until he picks something else.
    //
    // Equipment1 is his slot-4 item and equipment2 his slot-5 one
    // (see PlayerItemSlots). Slot 3 is ALWAYS a digging tool regardless of
    // class, so no kit needs to carry one.
    public static LoadoutSelection GetDefault(PlayerClass playerClass)
    {
        switch (playerClass)
        {
            case PlayerClass.Medic:
                return Make(GrenadeType.Smoke, EquipmentType.MedicalKit, EquipmentType.Bandages);
            case PlayerClass.Support:
                return Make(GrenadeType.Stick, EquipmentType.AmmoCrate, EquipmentType.AmmoPouch);
            case PlayerClass.Scout:
                return Make(GrenadeType.Flare, EquipmentType.FlareGun, EquipmentType.Periscope);
            case PlayerClass.Engineer:
                return Make(GrenadeType.Incendiary, EquipmentType.Toolbox, EquipmentType.GrenadeSatchel);
            case PlayerClass.Officer:
                return Make(GrenadeType.Smoke, EquipmentType.CommandWhistle, EquipmentType.Binoculars, DigTool.Sword);
            default:
                return Make(GrenadeType.Frag, EquipmentType.AmmoPouch, EquipmentType.Bandages);
        }
    }

    private static LoadoutSelection Make(GrenadeType grenade, EquipmentType equipment1, EquipmentType equipment2, DigTool digTool = DigTool.Shovel)
    {
        return new LoadoutSelection
        {
            weaponIndex = 0,
            grenade = grenade,
            equipment1 = equipment1,
            equipment2 = equipment2,
            digTool = digTool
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

    // Server-side check that a requested loadout is legal for the class: the grenade out
    // of the class's pool, the equipment two different ones out of the class's pool
    // (two grenades may be alike). What is not falls back to his usual one.
    public static LoadoutSelection Sanitize(PlayerClass playerClass, LoadoutSelection requested)
    {
        EquipmentType[] pool = GetEquipmentPool(playerClass);
        DigTool[] tools = GetDigToolPool(playerClass);
        LoadoutSelection usual = GetDefault(playerClass), result = requested;
        result.digTool = System.Array.IndexOf(tools, requested.digTool) >= 0 ? requested.digTool : tools[0];

        if (System.Array.IndexOf(GetGrenadePool(playerClass), requested.grenade) < 0)
        {
            result.grenade = usual.grenade;
        }

        if (System.Array.IndexOf(pool, result.equipment1) < 0)
        {
            result.equipment1 = usual.equipment1;
        }

        if (System.Array.IndexOf(pool, result.equipment2) < 0
            || (result.equipment2 == result.equipment1 && GrenadeOf(result.equipment2) == null))
        {
            result.equipment2 = result.equipment1 == usual.equipment2 ? usual.equipment1 : usual.equipment2;
        }

        return result;
    }
}
