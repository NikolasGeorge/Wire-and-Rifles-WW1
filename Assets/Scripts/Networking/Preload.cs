using UnityEngine;

// Loads what every soldier and every shot needs as the game starts. The first man to spawn
// and the first shot used to fetch it from disk, and the picture stood still meanwhile.
public static class Preload
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Load()
    {
        WeaponVisuals.Load();
        FortificationVisuals.Load();
        GrenadeVisuals.Load();

        if (!FrontAmbience.Headless)
        {
            SoldierKit.Load();
            ImpactEffects.Load();
            WeaponSounds.Load();
        }
    }
}
