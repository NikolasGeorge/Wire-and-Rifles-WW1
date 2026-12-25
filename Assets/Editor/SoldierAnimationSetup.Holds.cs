using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Where the left hand is on every two-handed gun, close up: holds-1.png and holds-2.png, a
// gun a column (the order is in the log): from his right, from his left, from below.
// Pictures only, changes nothing. Batch HoldsFromCommandLine.
public static partial class SoldierAnimationSetup
{
    public static void HoldsFromCommandLine()
    {
        var log = new StringBuilder("[Holds]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.8f;
        fill.transform.rotation = Quaternion.Euler(-20f, 60f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var guns = new List<(WeaponId gun, Team team)>();

        foreach (WeaponId gun in System.Enum.GetValues(typeof(WeaponId)))
        {
            if (WeaponProfiles.IsPistol(gun)) continue;
            guns.Add((gun, Team.AlliedPowers));
            if (visuals.GetWorld(gun, Team.AlliedPowers).model != visuals.GetWorld(gun, Team.CentralPowers).model) guns.Add((gun, Team.CentralPowers));
        }

        int half = (guns.Count + 1) / 2;

        for (int part = 0; part < 2; part++)
        {
            var some = guns.Skip(part * half).Take(half).ToArray();
            var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
            log.AppendLine("  holds-" + (part + 1) + ": " + string.Join(", ", some.Select(g => g.gun + (g.team == Team.CentralPowers ? " (Central)" : ""))));

            for (int view = 0; view < 3; view++)
            foreach ((WeaponId gun, Team team) in some)
            {
                Soldier man = Soldier.Spawn(AlliedSoldier, controller, avatar, new StringBuilder());
                WeaponVisuals.WorldWeapon world = visuals.GetWorld(gun, team);
                Carry(visuals, man, new Loadout { primary = world });
                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                Vector3 at = new Vector3(shots.Count * 60f, part * 100f, shots.Count * 60f), from = new[] { new Vector3(0.75f, 0.12f, 0.1f), new Vector3(-0.75f, 0.12f, 0.1f), new Vector3(0.3f, -0.65f, 0.25f) }[view];
                shots.Add((() => { man.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle); man.root.transform.position = at; }, () =>
                {
                    Vector3 hand = man.HandAt(false).grip;
                    return (hand + from, hand + Vector3.back * 0.08f);
                }));

                if (view > 0) continue;
                man.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle);
                log.AppendFormat("    {0} {1}: left hand {2:0.0} cm from the gun, right {3:0.0}\n", gun, team, Gap(man.HandAt(false).grip, man.driver.HeldInstance(1)) * 100f, Gap(man.HandAt(true).grip, man.driver.HeldInstance(1)) * 100f);
            }

            Sheet("Builds/soldier-shots", "holds-" + (part + 1), some.Length, shots.ToArray());
            Sheet("Builds/soldier-shots", "holds-" + (part + 1), some.Length, shots.ToArray());
        }

        Debug.Log(log.ToString());
        Finished();
    }
}
