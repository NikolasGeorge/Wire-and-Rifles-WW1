using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Support's two other machine guns, beside the Lewis gun (SoldierAnimationSetup.
// Lewis.cs): the MG 08/15 of the WW1 pack, fitted here, and the MG 42, which every gunner
// had before the Lewis gun and which keeps the hands and moving parts it had then. Batch:
// SoldierAnimationSetup.SetUpGunsFromCommandLine; every other gun stays exactly as it is.
// SetUpPistolsFromCommandLine does the same for the two pistols of the WW1 pack.
// Renders Builds/soldier-shots/mg08-hip.png, mg08-aim.png, mg42-*.png, reload-fp.png and
// reload-world.png.
public static partial class SoldierAnimationSetup
{
    public const string Mg08Path = Ww1 + "Weapons/Wep_MG_MG_08_01.prefab";
    public const string M1911Path = Ww1 + "Weapons/Wep_Pistol_M1911_01.prefab";
    public const string C96Path = Ww1 + "Weapons/Wep_Pistol_Mauser_C96_01.prefab";
    public const string Mp18Path = Ww1 + "Weapons/Wep_Smg_MP_18_01.prefab";
    private const string FittedBefore = "Assets/Data/Weapons/OldWeaponVisuals.asset";

    public static void SetUpGunsFromCommandLine()
    {
        var log = new StringBuilder("[Guns]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals old = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(FittedBefore);

        // As it was fitted then (only while that file is there).
        if (old != null)
        {
            WeaponVisuals.WeaponModel held = Object.Instantiate(old).models.First(e => e.weapon == WeaponId.Lmg);
            held.weapon = WeaponId.Mg42;
            visuals.models = visuals.models.Where(e => e.weapon != WeaponId.Mg42).Append(held).ToArray();
            WeaponVisuals.WorldWeapon[] seen = Object.Instantiate(old).worldWeapons.Where(e => e.weapon == WeaponId.Lmg).ToArray();
            foreach (WeaponVisuals.WorldWeapon gun in seen) gun.weapon = WeaponId.Mg42;
            visuals.worldWeapons = visuals.worldWeapons.Where(e => e.weapon != WeaponId.Mg42).Concat(seen).ToArray();
            EditorUtility.SetDirty(visuals);
            log.AppendLine("  MG 42: " + held.model.name + " as it was, " + seen.Length + " in others' hands");
        }

        FitAnew(visuals, log, new[] { WeaponId.Mg08 }, WeaponId.Lmg, WeaponId.Mg08, WeaponId.Mg42);
    }

    public static void SetUpPistolsFromCommandLine()
    {
        var log = new StringBuilder("[Guns]\n");
        FitAnew(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), log, new[] { WeaponId.M1911, WeaponId.C96 }, WeaponId.Pistol, WeaponId.M1911, WeaponId.C96);
    }

    // The guns that came last, one of every kind and the submachine guns (reload-*.png).
    public static void SetUpMoreGunsFromCommandLine()
    {
        WeaponId[] more = { WeaponId.K98k, WeaponId.Garand, WeaponId.Bar, WeaponId.Mp18, WeaponId.Mp40, WeaponId.Thompson, WeaponId.Stg44, WeaponId.HuntingShotgun };
        FitAnew(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), new StringBuilder("[Guns]\n"), more, WeaponId.Pistol, more);
    }

    // The rifles only one side has: the Lee-Enfield in his own hands, the German with a telescope.
    public static void SetUpSideRiflesFromCommandLine()
    {
        WeaponId[] both = { WeaponId.LeeEnfield, WeaponId.ScopedGewehr };
        FitAnew(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), new StringBuilder("[Guns]\n"), both, WeaponId.BoltAction, both);
    }

    // The elites' three (SoldierAnimationSetup.Elites.cs).
    public static void SetUpEliteGunsFromCommandLine()
    {
        WeaponId[] theirs = { WeaponId.TankGewehr, WeaponId.Flamethrower, WeaponId.SawnOff };
        EliteThingsAnew("TankGewehr", "Flamethrower", "SawnOff", "TankRound");
        FitAnew(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), new StringBuilder("[Guns]\n"), theirs, WeaponId.SemiAutoRifle, theirs);
    }

    // Whose shot and cases a gun without its own has.
    private static WeaponId SoundsLike(WeaponId gun, WeaponId otherwise) => gun == WeaponId.TankGewehr ? WeaponId.BoltAction : gun == WeaponId.SawnOff ? WeaponId.Shotgun : WeaponProfiles.IsSmg(gun) ? gun == WeaponId.Stg44 ? WeaponId.SemiAutoRifle : WeaponId.Pistol
        : WeaponProfiles.KindOf(gun) != gun ? WeaponProfiles.KindOf(gun) : otherwise;

    // The grip where the pistol's is, at the hip as well as aimed, and the front sight in the middle.
    private static void HoldLikeThePistol(WeaponVisuals visuals, WeaponVisuals.WeaponModel entry, StringBuilder log)
    {
        WeaponVisuals.WeaponModel like = visuals.Get(WeaponId.Pistol);
        Vector3 offset = like.modelOffset + like.grips.rightGrip * like.modelScale - entry.grips.rightGrip * entry.modelScale, moved = offset - entry.modelOffset;
        entry.modelOffset = offset;
        entry.aimPosition = new Vector3(entry.aimPosition.x - moved.x, entry.aimPosition.y - moved.y, like.aimPosition.z);

        // The sawn-off at arm's length: over its hammers and the lever to the bead in front.
        if (entry.weapon == WeaponId.SawnOff)
        {
            Vector3 eye = new Vector3(0f, 0.055f, -0.42f), bead = new Vector3(0f, 0.0367f, 0.298f), line = bead - eye;
            entry.aimEuler = new Vector3(-Mathf.Atan2(-line.y, line.z) * Mathf.Rad2Deg, 0f, 0f);
            entry.aimPosition = -(Quaternion.Euler(entry.aimEuler) * (offset + eye * entry.modelScale));
        }

        log.AppendFormat("  {0}: offset {1}, aim {2}, muzzle {3}\n", entry.weapon, offset.ToString("F3"), entry.aimPosition.ToString("F3"), entry.muzzle.ToString("F3"));
    }

    // anew: these are fitted from nothing each time, every other gun stays as it is.
    // Those in `same` sound like `like`, unless they have sounds of their own.
    private static void FitAnew(WeaponVisuals visuals, StringBuilder log, WeaponId[] anew, WeaponId like, params WeaponId[] same)
    {
        visuals.models = visuals.models.Where(e => !anew.Contains(e.weapon)).ToArray();
        visuals.worldWeapons = visuals.worldWeapons.Where(e => !anew.Contains(e.weapon)).ToArray();
        log.Append(WeaponModelSetup.SetUp(false));
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals before = Object.Instantiate(visuals);
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        BoltActionRifle rifle = player.GetComponent<BoltActionRifle>();
        Soldier soldier = Soldier.Spawn(AlliedSoldier, AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath), player.GetComponent<PlayerNetworkSetup>().soldierAvatar, log);
        AimHands hands = FitWeapons(visuals, soldier, false, log);
        FitFirstPersonGrips(visuals, hands, log);
        FitReloads(visuals, rifle, log);
        visuals.defaultGrips = before.defaultGrips;
        visuals.models = visuals.models.Select(e => anew.Contains(e.weapon) ? e : before.models.First(b => b.weapon == e.weapon)).ToArray();
        visuals.worldWeapons = visuals.worldWeapons.Select(e => anew.Contains(e.weapon) ? e : before.worldWeapons.First(b => b.weapon == e.weapon && b.team == e.team)).ToArray();
        foreach (WeaponVisuals.WeaponModel entry in visuals.models) if (anew.Contains(entry.weapon) && (WeaponProfiles.IsPistol(entry.weapon) || entry.weapon == WeaponId.SawnOff)) HoldLikeThePistol(visuals, entry, log);
        FitBayonets(visuals, rifle, log);
        EditorUtility.SetDirty(visuals);

        WeaponSounds sounds = AssetDatabase.LoadAssetAtPath<WeaponSounds>("Assets/Resources/WeaponSounds.asset");

        foreach (WeaponId gun in same)
        {
            if (sounds.Get(gun) != null) continue;
            WeaponSounds.Gun sound = Object.Instantiate(sounds).Get(SoundsLike(gun, like));
            sound.weapon = gun;
            if (gun == WeaponId.Flamethrower) FlameSounds(sound);
            sounds.guns = sounds.guns.Append(sound).ToArray();
            EditorUtility.SetDirty(sounds);
        }

        AssetDatabase.SaveAssets();
        Object.DestroyImmediate(soldier.root);
        ReloadPreviews(visuals, rifle, log, false, same);
        HoldPreviews(visuals, same);
        Debug.Log(log.ToString());
        Finished();
    }
}
