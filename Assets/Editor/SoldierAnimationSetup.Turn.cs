using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Pictures of a man who turns on the spot (TurnSteps): Builds/soldier-shots/turn.png.
public static partial class SoldierAnimationSetup
{
    public static void TurnFromCommandLine()
    {
        var log = new StringBuilder("[Turn]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);

        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers) });
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(3f, 0.1f, 3f);
        floor.transform.position = new Vector3(0f, -0.05f, 0f);

        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();
        const int frames = 9;

        foreach ((bool aims, float crouch, float way, Vector3 eye) in new[] { (false, 0f, 1f, new Vector3(1.4f, 1.9f, 3f)), (true, 0f, -1f, new Vector3(1.4f, 1.9f, 3f)), (true, 1f, 1f, new Vector3(1.4f, 1.9f, 3f)), (false, 0f, 1f, new Vector3(0.01f, 4.2f, 0.4f)) })
        {
            for (int i = 0; i < frames; i++)
            {
                float until = i * 0.125f;

                shots.Add((() =>
                {
                    // 130 degrees in three quarters of a second, then he stands.
                    float yaw = 0f;
                    soldier.driver.PreviewTurn(0f, 0f);

                    for (float t = 0f; t < until; t += 1f / 80f)
                    {
                        yaw = way * 130f * Mathf.Clamp01(t / 0.75f);
                        soldier.driver.PreviewTurn(yaw, 1f / 80f);
                    }

                    soldier.root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, yaw, 0f));
                    soldier.Pose(Vector2.zero, aims, crouch, 0f, null, 0f, HeldStance.Rifle);
                    Vector3 l = soldier.Bone(HumanBodyBones.LeftFoot).position, r = soldier.Bone(HumanBodyBones.RightFoot).position;
                    log.AppendFormat("  {0:0.00} s yaw {1,6:0.0}  left {2:0.00} {3:0.00} {4:0.00}  right {5:0.00} {6:0.00} {7:0.00}\n", until, yaw, l.x, l.y, l.z, r.x, r.y, r.z);
                }, () => (eye, new Vector3(0f, eye.y > 3f ? 0f : 0.8f, 0f))));
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "turn", frames, shots.ToArray());
        Debug.Log(log.ToString());
    }
}
