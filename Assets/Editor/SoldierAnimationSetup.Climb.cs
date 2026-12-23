using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Pictures of a man on a ladder as others see him (Builds/soldier-shots/climb.png),
// and where the ladder's rungs are (ClimbPoseRules.Rungs).
public static partial class SoldierAnimationSetup
{
    public static void ClimbFromCommandLine()
    {
        var log = new StringBuilder("[Climb]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("Prop_Ladder_01 t:Prefab")[0]));
        GameObject ladder = Object.Instantiate(prefab);
        Mesh mesh = ladder.GetComponentsInChildren<MeshFilter>()[0].sharedMesh;
        MeshCollider feel = ladder.GetComponentsInChildren<MeshFilter>()[0].gameObject.AddComponent<MeshCollider>();
        feel.sharedMesh = mesh;
        Physics.SyncTransforms();
        float from = -1f;
        log.Append("  rungs:");

        for (float y = 0.02f; y < 2.6f; y += 0.01f)
        {
            bool there = feel.Raycast(new Ray(new Vector3(0f, y, -1f), Vector3.forward), out _, 2f);
            if (there && from < 0f) from = y;
            if (!there && from >= 0f) { log.AppendFormat(" {0:0.00}", (from + y) * 0.5f); from = -1f; }
        }

        log.Append('\n');
        ladder.transform.rotation = Quaternion.Euler(FortificationManager.LadderLean, 0f, 0f);
        LadderClimbZone zone = ladder.AddComponent<LadderClimbZone>();
        Bounds shape = mesh.bounds;
        zone.Measured(shape);

        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers) });
        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();
        float[] heights = { 0.2f, 0.4f, 0.6f, 0.8f, 1f, 1.3f, 1.6f };

        void At(float along, float yaw)
        {
            soldier.root.transform.SetPositionAndRotation(ladder.transform.TransformPoint(new Vector3(0f, along, 0f)) + Vector3.back * 0.3f, Quaternion.Euler(0f, yaw, 0f));
            soldier.driver.PreviewClimb(zone);
            soldier.Pose(Vector2.zero, false, 0f, -20f, null, 0f, HeldStance.Rifle);

            foreach ((HumanBodyBones upper, HumanBodyBones end) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand),
                (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot) })
            {
                Vector3 local = zone.Local(soldier.Bone(end).position);
                log.AppendFormat(" {0} along {1:0.00} off {2:0.00} stretched {3:0.00}|", end, local.y, local.z, Vector3.Distance(soldier.Bone(upper).position, soldier.Bone(end).position));
            }

            log.Append('\n');
        }

        foreach (Vector3 eye in new[] { new Vector3(3.2f, 1.6f, -0.6f), new Vector3(-1.6f, 1.9f, -3f) })
        {
            shots.AddRange(heights.Select(h => ((System.Action)(() => At(h, eye.x > 0f ? 0f : 50f)),
                (System.Func<(Vector3, Vector3)>)(() => (eye + Vector3.up * h * 0.5f, new Vector3(0f, 1f + h * 0.8f, 0.2f))))));
        }

        // A jump, and pulling himself over the edge of a trench.
        GameObject bank = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bank.transform.localScale = new Vector3(3f, 1.4f, 2f);
        bank.transform.position = new Vector3(0f, -50f, 0f);

        void Air(float up, float air, bool holds)
        {
            ladder.SetActive(false);
            bank.transform.position = new Vector3(0f, holds ? 0.7f : -50f, 1.45f);
            soldier.driver.PreviewClimb(null);
            soldier.root.transform.SetPositionAndRotation(new Vector3(0f, up, 0f), Quaternion.identity);
            soldier.driver.PreviewAir(air, holds ? new Vector3(0f, 1.4f, 0.5f) : (Vector3?)null);
            soldier.Pose(new Vector2(0f, 1f), false, 0f, 0f, null, 0f, HeldStance.Rifle);
        }

        foreach ((float up, float air, bool holds) in new[] { (0.2f, 0.4f, false), (0.6f, 1f, false), (0.8f, 1f, false), (0.05f, 0.3f, true), (0.4f, 1f, true), (0.7f, 1f, true), (0.95f, 1f, true) })
        {
            shots.Add((() => Air(up, air, holds), () => (new Vector3(-3.3f, 1.7f, 0.5f), new Vector3(0f, 1f + up * 0.5f, 0.3f))));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "climb", heights.Length, shots.ToArray());
        ladder.SetActive(true);
        soldier.root.SetActive(false);
        bank.SetActive(false);
        OwnClimb(visuals, zone, bank);
        Debug.Log(log.ToString());
    }

    // The same as he sees it himself: climb-fp.png.
    private static void OwnClimb(WeaponVisuals visuals, LadderClimbZone zone, GameObject bank)
    {
        const int width = 480, height = 300;
        var man = new GameObject("Man").transform;
        var eye = new GameObject("Eye");
        eye.transform.SetParent(man, false);
        eye.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        Camera cam = eye.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.fieldOfView = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        GameObject armsRoot = Object.Instantiate(visuals.alliedArms, eye.transform);
        armsRoot.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
        FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(armsRoot);
        foreach (SkinnedMeshRenderer skin in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        (float along, float pitch)[] rungs = { (0.2f, 0f), (0.4f, 0f), (0.6f, 0f), (0.8f, 0f), (0.8f, -30f), (1.1f, 10f) };
        float[] edges = { 1.4f, 1.1f, 0.8f, 0.5f };
        int count = rungs.Length + edges.Length, columns = 5;
        var sheet = new Texture2D(width * columns, height * 2, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int i = 0; i < count; i++)
        {
            SettleArms(arms, HeldStance.Kit, true);
            bool climbs = i < rungs.Length;
            zone.gameObject.SetActive(climbs);
            bank.SetActive(!climbs);

            if (climbs)
            {
                man.position = zone.transform.TransformPoint(new Vector3(0f, rungs[i].along, 0f)) + Vector3.back * 0.22f;
                eye.transform.localRotation = Quaternion.Euler(rungs[i].pitch, 0f, 0f);
                FirstPersonView.OnRungs(arms, zone, man.position, 1f, eye.transform);
            }
            else
            {
                float up = edges[i - rungs.Length];
                man.position = Vector3.zero;
                eye.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
                bank.transform.position = new Vector3(0f, up - 0.7f, 1.45f);
                FirstPersonView.OnEdge(arms, new Vector3(0f, up, 0.65f), man, 1f, eye.transform);
            }

            cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, width, height), i % columns * width, (1 - i / columns) * height);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/climb-fp.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
    }
}
