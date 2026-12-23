using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// What a man sees as he dies (DeathEye). Batch: SoldierAnimationSetup.
// DeathViewsFromCommandLine renders Builds/soldier-shots/death-view.png, a row
// per way to die, and logs how fast the view turns and how low it comes.
public static partial class SoldierAnimationSetup
{
    public static void DeathViewsFromCommandLine()
    {
        SimulationMode mode = Physics.simulationMode;

        try
        {
            RenderDeathViews();
        }
        finally
        {
            Physics.simulationMode = mode;
        }
    }

    private static void RenderDeathViews()
    {
        var log = new StringBuilder("[Death]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Physics.simulationMode = SimulationMode.Script;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(80f, 1f, 80f);
        floor.transform.position = Vector3.down * 0.5f;
        floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };

        // Something to see which way is which.
        for (int i = 0; i < 12; i++)
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.transform.localScale = new Vector3(0.6f, 3f, 0.6f);
            post.transform.position = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 14f + Vector3.up * 1.5f;
            post.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = i == 0 ? Color.red : new Color(0.3f, 0.35f, 0.3f) };
        }

        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = new Vector3(4f, 2.2f, 0.4f);
        wall.transform.position = new Vector3(0f, 1.1f, -1.4f);

        Camera cam = new GameObject("Eye").AddComponent<Camera>();
        cam.nearClipPlane = 0.1f;
        cam.fieldOfView = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);

        const int width = 336, height = 210;
        const float step = 1f / 60f;
        float[] times = { 0f, 0.15f, 0.3f, 0.45f, 0.65f, 0.9f, 1.3f, 2.4f };
        var sheet = new Texture2D(width * times.Length, height * Deaths.Length, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int row = 0; row < Deaths.Length; row++)
        {
            var death = Deaths[row];
            wall.SetActive(death.name.Contains("wall"));
            Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);
            soldier.driver.SetPrimary(visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers));
            soldier.Pose(death.walking.sqrMagnitude > 0f ? Vector2.up : Vector2.zero, false, death.crouched ? 1f : 0f, 0f, null, 0f, HeldStance.Rifle);

            foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.forceMatrixRecalculationPerRender = true;
            }

            Transform head = soldier.Bone(HumanBodyBones.Head);
            var eye = new DeathEye(soldier.animator, new Vector3(0f, death.crouched ? 1.06f : 1.6f, 0f), Quaternion.identity, Physics.DefaultRaycastLayers);
            head.localScale *= 0.01f;
            SoldierRagdoll ragdoll = SoldierRagdoll.Go(soldier.animator, death.walking, SoldierRagdoll.PushFor(death.cause, Vector3.back, death.strength), death.head, 3);
            Physics.SyncTransforms();
            float now = 0f, fastest = 0f, lowest = 9f, jumps = 0f, headFastest = 0f;
            int next = 0;

            while (next < times.Length)
            {
                if (now >= times[next] - 0.001f)
                {
                    cam.transform.SetPositionAndRotation(eye.Position, eye.Rotation);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, width, height), next * width, (Deaths.Length - 1 - row) * height);
                    next++;
                }

                Quaternion before = eye.Rotation, headBefore = head.rotation;
                Vector3 at = eye.Position;

                if (ragdoll.Moving)
                {
                    Physics.Simulate(step);
                    ragdoll.Step(step);
                }

                eye.Step(step);
                now += step;
                fastest = Mathf.Max(fastest, Quaternion.Angle(before, eye.Rotation) / step);
                headFastest = Mathf.Max(headFastest, Quaternion.Angle(headBefore, head.rotation) / step);
                jumps = Mathf.Max(jumps, Vector3.Distance(at, eye.Position) / step);
                lowest = Mathf.Min(lowest, eye.Position.y);
            }

            log.AppendFormat("  {0}: view turns at most {1:0} deg/s (his head {2:0}), moves at most {3:0.0} m/s, lowest {4:0.00} m, ends {5:0.00} m from the head, looking {6}\n",
                death.name, fastest, headFastest, jumps, lowest, Vector3.Distance(eye.Position, head.position), (eye.Rotation * Vector3.forward).ToString("0.0"));
            Object.DestroyImmediate(soldier.root);
        }

        sheet.Apply();
        Directory.CreateDirectory("Builds/soldier-shots");
        File.WriteAllBytes("Builds/soldier-shots/death-view.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Debug.Log(log.ToString());
    }
}
