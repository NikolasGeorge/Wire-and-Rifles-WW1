using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Where the bayonet goes on every gun that has one (WeaponProfiles.HasBayonet): its
// guard just behind the muzzle, its handle along under the barrel. Batch
// BayonetsFromCommandLine fits only these and renders bayonets.png.
public static partial class SoldierAnimationSetup
{
    private static void FitBayonets(WeaponVisuals visuals, BoltActionRifle rifle, StringBuilder log)
    {
        // The British sword bayonet of 1907, ours, and a broad German knife bayonet.
        visuals.alliedBayonet = BritishBayonet(true);
        visuals.centralBayonet = OrFinished(Ww1 + "Weapons/Wep_Melee_Knife_03.prefab");

        GameObject copy = Object.Instantiate(rifle.weaponHolder.gameObject);
        FitBayonet(visuals.defaultGrips, WeaponId.BoltAction, ModelPoints(copy), 1f, log);
        Object.DestroyImmediate(copy);

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            FitBayonet(entry.grips, entry.weapon, Measure(entry.model, entry), entry.modelScale, log);
        }

        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        float boneScale = man.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("RightHand")).lossyScale.x;
        Object.DestroyImmediate(man);

        foreach (WeaponVisuals.WorldWeapon entry in visuals.worldWeapons)
        {
            FitBayonet(entry.grips, entry.weapon, Measure(entry.model, visuals.Get(entry.weapon)), entry.gripScale * boneScale, log);
        }
    }

    private static void FitBayonet(WeaponVisuals.HandGrips g, WeaponId weapon, List<Vector3> points, float scale, StringBuilder log)
    {
        g.bayonet = WeaponProfiles.HasBayonet(weapon);

        if (!g.bayonet)
        {
            return;
        }

        Quaternion toModel = Quaternion.LookRotation(g.forward, g.up), toGun = Quaternion.Inverse(toModel);
        Vector3[] gun = points.Select(p => toGun * p * scale).ToArray();
        float tip = gun.Max(p => p.z);
        Vector3[] muzzle = gun.Where(p => p.z > tip - 0.015f).ToArray();
        float x = (muzzle.Min(p => p.x) + muzzle.Max(p => p.x)) * 0.5f;

        // Under the lowest of what is there: the barrel, a cleaning rod, a second tube.
        float low = gun.Where(p => p.z > tip - 0.1f && Mathf.Abs(p.x - x) < 0.02f).Min(p => p.y);
        var at = new Vector3(x, low - 0.011f, tip - 0.02f);
        g.bayonetPoint = toModel * at / scale;
        log.AppendFormat("  {0}: bayonet at {1}, muzzle {2:0.000} high\n", weapon, at.ToString("F3"), muzzle.Average(p => p.y));
    }

    public static void BayonetsFromCommandLine()
    {
        var log = new StringBuilder("[Bayonets]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();
        FitBayonets(visuals, rifle, log);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        HoldPreviews(visuals, new[] { WeaponId.BoltAction, WeaponId.ScopedBoltAction, WeaponId.SemiAutoRifle, WeaponId.Shotgun, WeaponId.Thompson, WeaponId.Mp40 });
        showCharge = true;
        ReloadPreviews(visuals, rifle, log, false, WeaponId.BoltAction, WeaponId.K98k, WeaponId.SemiAutoRifle, WeaponId.Shotgun, WeaponId.Thompson, WeaponId.Mp18);
        showCharge = false;
        Debug.Log(log.ToString());
        Finished();
    }
}

// bayonets.png: every gun with its bayonet as others see it aimed, at the hip and close up.
public static partial class SoldierAnimationSetup
{
    private static void HoldPreviews(WeaponVisuals visuals, WeaponId[] guns)
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects, UnityEditor.SceneManagement.NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        var log = new StringBuilder();
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        Soldier soldier = Soldier.Spawn(AlliedSoldier, AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath), setup.soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (int view in new[] { 0, 1, 2 })
        foreach (WeaponId gun in guns)
        {
            shots.Add((() =>
            {
                WeaponVisuals.WorldWeapon world = visuals.GetWorld(gun, Team.AlliedPowers);
                Carry(visuals, soldier, new Loadout { primary = world });
                Bayonet.Fix(soldier.driver.HeldInstance(1).transform, world.grips, (int)gun % 2 == 0 ? Team.AlliedPowers : Team.CentralPowers);
                soldier.Pose(Vector2.zero, view != 1, 0f, 0f, null, 0f, world.stance);
            }, () =>
            {
                Transform blade = soldier.driver.HeldInstance(1).transform.Find(Bayonet.Name);
                if (view == 2 && blade != null) return (blade.position + new Vector3(0.62f, 0.12f, 0.1f), blade.position + Vector3.forward * 0.06f);
                return view == 2 ? (new Vector3(0.95f, 1.5f, 0.55f), new Vector3(0.1f, 1.38f, 0.42f))
                    : (new Vector3(2.3f, 1.55f, 1f), new Vector3(0f, 1.15f, 0.4f));
            }));
        }

        Sheet("Builds/soldier-shots", "bayonets", guns.Length, shots.ToArray());
        Sheet("Builds/soldier-shots", "bayonets", guns.Length, shots.ToArray());
        shots.Clear();

        // The charge: running (two moments), the blade in, drawn out; from the side and from the front.
        foreach (bool front in new[] { false, true })
        foreach ((HeldAction action, float at) in new[] { (HeldAction.None, 0f), (HeldAction.Charge, 0.4f), (HeldAction.Charge, 0.45f), (HeldAction.Thrust, 0.25f), (HeldAction.Thrust, 0.7f) })
        {
            shots.Add((() =>
            {
                WeaponVisuals.WorldWeapon world = visuals.GetWorld(guns[0], Team.AlliedPowers);
                Carry(visuals, soldier, new Loadout { primary = world });
                Bayonet.Fix(soldier.driver.HeldInstance(1).transform, world.grips, Team.AlliedPowers);
                soldier.Pose(action == HeldAction.Thrust ? Vector2.zero : new Vector2(0f, 7f), false, 0f, 0f, null, 0f, world.stance, 1, action, at);
            }, () => front ? (new Vector3(0.7f, 1.6f, 3f), new Vector3(0f, 1.05f, 0.3f)) : (new Vector3(3f, 1.5f, 0.6f), new Vector3(0f, 1f, 0.45f))));
        }

        Sheet("Builds/soldier-shots", "charge", 5, shots.ToArray());
        Sheet("Builds/soldier-shots", "charge", 5, shots.ToArray());
        Object.DestroyImmediate(soldier.root);
    }
}
