using System;

// What gas, smoke and fire go round, and what they go through: furniture, boxes,
// barrels, trees and wire are no cover from them; walls are. Pure for unit tests.
public static class CloudRules
{
    // Of the pack's small pieces these are walls all the same.
    private static readonly string[] Walls = { "Sandbag_Wall", "Barricade", "Iron_Sheet", "Wood_Tent" };
    private static readonly string[] Loose = { "Prop_", "Chr_", "Env_Tree", "Env_Small", "Equipment" };

    // Anything without a name of the pack's is a wall from this size on, metres.
    public const float WallFrom = 1.1f;

    // null = its name does not say.
    public static bool? StopsByName(string name)
    {
        if (Has(name, "Wire") || Has(name, "Fence"))
        {
            return false;
        }

        foreach (string wall in Walls)
        {
            if (Has(name, wall))
            {
                return true;
            }
        }

        foreach (string loose in Loose)
        {
            if (name.StartsWith(loose, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return name.StartsWith("Bld_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Veh_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Env_", StringComparison.OrdinalIgnoreCase) ? true : (bool?)null;
    }

    private static bool Has(string name, string part) => name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
}

// An incendiary's fire: low, and quick over the floor.
public static class FireRules
{
    public static FlowStyle Flow(float radius) => new FlowStyle { Cell = 0.8f, Reach = radius, Tall = 2f, Least = 1.3f, GrowSeconds = 0.9f, SeepSpeed = 2f, LowPull = 0.6f, Drop = 1.2f };
}
