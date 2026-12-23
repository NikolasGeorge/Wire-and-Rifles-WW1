using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Swinging the shovel, pickaxe and axe: where the head of the tool is from the
// click to the end, as others see it and in his own view, against the moment
// the blow lands (HeldActionRules.SwingHitSeconds). Batch:
// SoldierAnimationSetup.SwingsFromCommandLine; renders
// Builds/soldier-shots/swing.png (above: others, below: his own view).
public static partial class SoldierAnimationSetup
{
    // Builds/soldier-shots/swing-fp.png: shovel, pickaxe, axe.
    private static void SwingOwnView(WeaponVisuals visuals, float[] times, StringBuilder log)
    {
        var eye = new GameObject("Eye");
        eye.transform.position = new Vector3(0f, 1.6f, 0f);
        Camera cam = eye.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.fieldOfView = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        var motion = new GameObject("ViewMotion").transform;
        motion.SetParent(eye.transform, false);
        string[] tools = { "Shovel", "Pickaxe", "Axe" };
        const int width = 360, height = 225;
        var sheet = new Texture2D(width * times.Length, height * tools.Length, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int w = 0; w < tools.Length; w++)
        {
            WeaponVisuals.WorldItem item = visuals.GetItem(tools[w]);
            bool shovel = tools[w] == "Shovel" && visuals.shovel != null;
            GameObject shown = Object.Instantiate(shovel ? visuals.shovel : item.model, motion);
            shown.transform.SetLocalPositionAndRotation(shovel ? visuals.shovelPosition : item.fpPosition, Quaternion.Euler(shovel ? visuals.shovelEuler : item.fpEuler));
            shown.transform.localScale = Vector3.one * (shovel ? visuals.shovelScale : item.fpScale);
            GameObject armsRoot = Object.Instantiate(visuals.alliedArms, eye.transform);
            armsRoot.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
            FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(armsRoot);
            foreach (SkinnedMeshRenderer skin in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var held = new FirstPersonView.Held { model = shown.transform, grips = item.grips, stance = item.stance, weapon = false, edged = tools[w] != "Shovel" };
            Vector3 head = shown.transform.InverseTransformPoint(shown.GetComponentsInChildren<MeshFilter>()
                .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)))
                .OrderByDescending(p => (p - shown.transform.TransformPoint(item.grips.rightGrip)).sqrMagnitude).First());
            log.AppendFormat("  {0}, own view: seconds: right, up, ahead of the eye\n   ", tools[w]);

            void PoseAt(float s)
            {
                motion.localPosition = Vector3.zero;
                motion.localRotation = Quaternion.identity;
                HeldPose pose = HeldActionRules.Evaluate(HeldAction.Swing, s / HeldActionRules.SwingSeconds);
                FirstPersonView.PlaceMotionRoot(motion, held, pose, Vector3.zero, Vector3.zero);
                SettleArms(arms, held.stance, held.grips.leftHand || pose.swing > 0.5f);
                FirstPersonView.PoseArms(arms, held, pose, cam.transform, 0.085f, 0.03f);
            }

            for (float s = 0f; s < 0.95f; s += 0.05f)
            {
                PoseAt(s);
                Vector3 p = cam.transform.InverseTransformPoint(shown.transform.TransformPoint(head));
                log.AppendFormat(" {0:0.00}: {1:0.0} {2:0.0} {3:0.0} |", s, p.x, p.y, p.z);
            }

            log.Append('\n');

            for (int i = 0; i < times.Length; i++)
            {
                PoseAt(times[i]);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, width, height), i * width, (tools.Length - 1 - w) * height);
            }

            Object.DestroyImmediate(armsRoot);
            Object.DestroyImmediate(shown);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/swing-fp.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
    }

    public static void SwingsFromCommandLine()
    {
        var log = new StringBuilder("[Swing]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;

        float[] times = { 0f, 0.15f, 0.3f, 0.38f, 0.45f, 0.52f, 0.65f, 0.85f };
        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();

        float pitch = 0f;
        int slot = 3;

        foreach (string tool in new[] { "Shovel", "Pickaxe", "Axe" })
        {
            slot = tool == "Axe" ? 4 : 3;
            void Take()
            {
                var loadout = new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers) };
                slot = tool == "Axe" ? 4 : 3;
                loadout.items[slot] = visuals.GetItem(tool);
                Carry(visuals, soldier, loadout);
            }

            Take();
            At(0f);
            Transform held = soldier.driver.HeldInstance(slot).transform;
            Vector3 grip = soldier.Bone(HumanBodyBones.RightHand).position;
            Vector3 head = held.InverseTransformPoint(held.GetComponentsInChildren<MeshFilter>()
                .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).OrderByDescending(p => (p - grip).sqrMagnitude).First());
            log.AppendFormat("  {0}, others: seconds: right, up, ahead of the head of the tool\n   ", tool);

            for (float s = 0f; s < 1.2f; s += 0.05f)
            {
                At(s);
                Vector3 p = held.TransformPoint(head);
                log.AppendFormat(" {0:0.00}: {1:0.0} {2:0.0} {3:0.0} |", s, p.x, p.y, p.z);
            }

            log.Append('\n');

            float worstRight = 0f, worstLeft = 0f;

            for (float s = 0.02f; s < 0.88f; s += 0.04f)
            {
                At(s);
                worstRight = Mathf.Max(worstRight, WristBend(soldier.Bone(HumanBodyBones.RightLowerArm), soldier.Bone(HumanBodyBones.RightHand)));
                worstLeft = Mathf.Max(worstLeft, WristBend(soldier.Bone(HumanBodyBones.LeftLowerArm), soldier.Bone(HumanBodyBones.LeftHand)));
            }

            log.AppendFormat("    wrists bent at most: right {0:0}, left {1:0}\n", worstRight, worstLeft);

            // Looking ahead, and for the shovel down at the ground too.
            foreach (float down in tool == "Shovel" ? new[] { 0f, 45f } : new[] { 0f })
            {
                shots.AddRange(times.Select(s => ((System.Action)(() =>
                {
                    if (s == times[0]) Take();
                    pitch = down;
                    slot = tool == "Axe" ? 4 : 3;
                    At(s);
                    pitch = 0f;
                }), (System.Func<(Vector3, Vector3)>)(() => (new Vector3(3f, 1.5f, 1.3f), new Vector3(0f, 1.05f, 0.35f))))));
            }
        }

        void At(float seconds) => soldier.Pose(Vector2.zero, false, 0f, pitch, null, 0f, HeldStance.Tool, slot, HeldAction.Swing, seconds / HeldActionRules.SwingSeconds);

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "swing", times.Length, shots.ToArray());
        shots.Clear();

        foreach ((HeldAction task, int from, string item, float down) in new[]
        {
            (HeldAction.Mask, 1, "", 0f), (HeldAction.Bandage, 5, "Bandages", 0f),
            (HeldAction.BandageMate, 5, "Bandages", 10f), (HeldAction.Revive, 1, "", 45f), (HeldAction.Build, 1, "", 25f), (HeldAction.Build, 3, "Shovel", 25f)
        })
        {
            foreach (float t in new[] { 0.12f, 0.26f, 0.42f, 0.55f, 0.7f, 0.95f })
            {
                shots.Add((() =>
                {
                    var loadout = new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers) };
                    if (from == 5) loadout.items[5] = visuals.GetItem(item);
                    if (t == 0.12f) Carry(visuals, soldier, loadout);
                    soldier.Pose(Vector2.zero, false, 0f, down, null, 0f, from == 5 ? visuals.GetItem(item).stance : HeldStance.Rifle, from, task, t);
                }, () => (new Vector3(1.6f, 1.55f, 1.7f), new Vector3(0f, 1.2f, 0.2f))));
            }
        }

        Sheet("Builds/soldier-shots", "hands", 6, shots.ToArray());
        Object.DestroyImmediate(soldier.root);
        SwingOwnView(visuals, times, log);
        Debug.Log(log.ToString());
    }
}
