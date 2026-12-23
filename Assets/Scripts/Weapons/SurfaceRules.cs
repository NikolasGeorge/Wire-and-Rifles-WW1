using System;

// What a bullet struck, for the impact effect (ImpactEffects).
public enum ImpactSurface : byte
{
    Dirt = 0,
    Wood = 1,
    Stone = 2,
    Metal = 3,
    Sandbag = 4,
    Flesh = 5
}

// Surfaces by object name: the map's packs name every piece for what it is
// (Prop_Fence_01, Bld_Bunker_01, Veh_Whippet...). Terrain and people are
// told apart by their components (ImpactEffects). Pure for unit tests.
public static class SurfaceRules
{
    // First match wins, so the exceptions stand before the general names
    // (a plank bridge over a trench is wood, the canal bridges are stone).
    private static readonly (string part, ImpactSurface surface)[] Names =
    {
        ("sandbag", ImpactSurface.Sandbag),

        // Built pieces are named Fortification_<type>_<n>.
        ("trenchwall", ImpactSurface.Wood),
        ("trench_timber", ImpactSurface.Wood),
        ("firestep", ImpactSurface.Wood),
        ("trench_step", ImpactSurface.Wood),
        ("ammocrate", ImpactSurface.Metal),
        ("medcrate", ImpactSurface.Metal),

        ("env_trench", ImpactSurface.Dirt),
        ("trench_earth", ImpactSurface.Dirt),
        ("prop_trench", ImpactSurface.Wood),
        ("wood", ImpactSurface.Wood),
        ("plank", ImpactSurface.Wood),
        ("fence", ImpactSurface.Wood),
        ("tree", ImpactSurface.Wood),
        ("log", ImpactSurface.Wood),
        ("crate", ImpactSurface.Wood),
        ("slatbox", ImpactSurface.Wood),
        ("barricade", ImpactSurface.Wood),
        ("barrel", ImpactSurface.Wood),
        ("ladder", ImpactSurface.Wood),
        ("powerpole", ImpactSurface.Wood),
        ("bench", ImpactSurface.Wood),
        ("table", ImpactSurface.Wood),
        ("chair", ImpactSurface.Wood),
        ("wardrobe", ImpactSurface.Wood),
        ("sign", ImpactSurface.Wood),
        ("grave", ImpactSurface.Wood),
        ("stretcher", ImpactSurface.Wood),
        ("duckboard", ImpactSurface.Wood),
        ("wire", ImpactSurface.Metal),
        ("iron", ImpactSurface.Metal),
        ("corrugated", ImpactSurface.Metal),
        ("veh_", ImpactSurface.Metal),
        ("wep_", ImpactSurface.Metal),
        ("prop_shell", ImpactSurface.Metal),
        ("rail_", ImpactSurface.Metal),
        ("prop_tin", ImpactSurface.Metal),
        ("prop_milk", ImpactSurface.Metal),
        ("prop_bucket", ImpactSurface.Metal),
        ("prop_bed", ImpactSurface.Metal),
        ("ammobox", ImpactSurface.Metal),
        ("medbox", ImpactSurface.Metal),
        ("toolbox", ImpactSurface.Metal),
        ("mound", ImpactSurface.Dirt),
        ("crater", ImpactSurface.Dirt),
        ("terrain", ImpactSurface.Dirt),
        ("ground", ImpactSurface.Dirt),
        ("tent", ImpactSurface.Sandbag),
        ("bld_", ImpactSurface.Stone),
        ("bunker", ImpactSurface.Stone),
        ("bridge", ImpactSurface.Stone),
        ("house", ImpactSurface.Stone),
        ("wall", ImpactSurface.Stone),
        ("rock", ImpactSurface.Stone),
        ("rubble", ImpactSurface.Stone)
    };

    public static bool TryFromName(string name, out ImpactSurface surface)
    {
        surface = ImpactSurface.Stone;

        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        foreach ((string part, ImpactSurface found) in Names)
        {
            if (name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                surface = found;
                return true;
            }
        }

        return false;
    }
}
