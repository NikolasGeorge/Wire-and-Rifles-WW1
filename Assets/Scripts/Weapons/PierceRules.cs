using System;

// How much cover a bullet of the anti-tank rifle goes through (the user's wish): so many
// metres of anything solid in all, one piece behind another, and never the ground or the
// concrete of a bunker. Whoever stands behind it is hit as if it were not there. Every
// other bullet stops at the first thing it strikes. No Unity dependency, so the test
// project compiles this file directly.
public static class PierceRules
{
    // A trench wall is 0.74 m thick, sandbags half a metre, the wall of a house 0.3.
    public const float TankGewehr = 0.9f;

    // More pieces than this it does not get through, however thin.
    public const int Pieces = 4;

    public static float DepthOf(WeaponId weapon) => weapon == WeaponId.TankGewehr ? TankGewehr : 0f;

    // By what it is called; the ground is asked for elsewhere.
    public static bool Stops(string name) => name != null
        && (name.IndexOf("Bunker", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0);
}
