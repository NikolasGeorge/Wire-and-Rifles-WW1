using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The linen a revived man has round an arm or a thigh (SoldierKit.Bandage), wound
// round his own sleeve by feeling its surface. Batch: DressingsFromCommandLine,
// renders dressings.png. Colours are in the two .mat files beside the meshes.
public static partial class SoldierAnimationSetup
{
    private const string DressingPath = "Assets/Prefabs/Equipment/Dressings_";

    // Along the limb (0 = its joint, 1 = the next one) and how wide (metres).
    private static readonly (HumanBodyBones bone, HumanBodyBones next, float along, float wide)[] Wounds =
    {
        (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.56f, 0.085f),
        (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.6f, 0.08f),
        (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.72f, 0.1f)
    };

    public static void DressingsFromCommandLine()
    {
        var log = new StringBuilder("[Dressings]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpDressings(log);
        DressingPreviews(log);
        Debug.Log(log.ToString());
    }

    private static Material DressingPaint(string name, Color colour)
    {
        string path = DressingPath + name + ".mat";
        Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (paint == null)
        {
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
            paint.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(paint, path);
        }

        return paint;
    }

    private static void SetUpDressings(StringBuilder log)
    {
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        kit.linen = DressingPaint("Linen", new Color(0.6f, 0.56f, 0.46f));
        kit.stain = DressingPaint("Stain", new Color(0.25f, 0.15f, 0.1f));

        foreach (SoldierKit.Side side in kit.sides)
        {
            bool allied = side.team == Team.AlliedPowers;
            GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(allied ? AlliedSoldier : CentralSoldier));
            man.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            SkinnedMeshRenderer skin = man.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0"));
            Animator animator = man.GetComponentInChildren<Animator>(true);

            if (animator == null)
            {
                Transform rigRoot = skin.rootBone;
                while (rigRoot.parent != null && rigRoot.parent != man.transform) rigRoot = rigRoot.parent;
                animator = rigRoot.gameObject.AddComponent<Animator>();
            }

            animator.avatar = avatar;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var feel = new GameObject("Body").AddComponent<MeshCollider>();
            feel.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            feel.transform.localScale = skin.transform.lossyScale;
            feel.sharedMesh = baked;
            Physics.SyncTransforms();

            string path = DressingPath + (allied ? "Eng" : "Ger") + ".asset";
            List<Mesh> made = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList();
            var all = new SoldierKit.Dressing[Wounds.Length];

            for (int i = 0; i < Wounds.Length; i++)
            {
                string name = "Dressing_" + Wounds[i].bone;
                Mesh mesh = made.Find(m => m.name == name);
                bool known = mesh != null;
                if (!known) mesh = new Mesh { name = name };
                Wind(mesh, feel, animator.GetBoneTransform(Wounds[i].bone), animator.GetBoneTransform(Wounds[i].next), Wounds[i].along, Wounds[i].wide, i, log);

                if (known) EditorUtility.SetDirty(mesh);
                else if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);

                all[i] = new SoldierKit.Dressing { bone = Wounds[i].bone, mesh = mesh };
            }

            side.dressings = all;
            Object.DestroyImmediate(feel.gameObject);
            Object.DestroyImmediate(man);
        }

        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
    }

    // Three turns, each a little over the one before, and the knot on the outside.
    private static void Wind(Mesh mesh, MeshCollider feel, Transform bone, Transform next, float along, float wide, int which, StringBuilder log)
    {
        const int around = 10;
        Vector3 axis = (next.position - bone.position).normalized, middle = Vector3.Lerp(bone.position, next.position, along);
        Vector3 out_ = Vector3.ProjectOnPlane(new Vector3(Mathf.Sign(middle.x), 0f, 0.4f), axis).normalized, side = Vector3.Cross(axis, out_);
        (float at, float over)[] rings = { (-0.5f, 0.002f), (-0.47f, 0.0125f), (-0.17f, 0.014f), (-0.15f, 0.0105f), (0.17f, 0.0145f), (0.19f, 0.011f), (0.46f, 0.0135f), (0.5f, 0.002f) };
        var spots = new Vector3[rings.Length, around];
        float least = 9f, most = 0f;

        for (int r = 0; r < rings.Length; r++)
        {
            var radii = new float[around];

            for (int a = 0; a < around; a++)
            {
                float turn = a * Mathf.PI * 2f / around;
                Vector3 way = out_ * Mathf.Cos(turn) + side * Mathf.Sin(turn);
                Vector3 centre = middle + axis * (rings[r].at * wide + 0.008f * Mathf.Sin(turn + r * 0.9f));
                radii[a] = feel.Raycast(new Ray(centre + way * 0.14f, -way), out RaycastHit hit, 0.14f) ? 0.14f - hit.distance : 0f;
            }

            // Where the body is in the way (his armpit), as wide as the rest.
            float usual = radii.Where(x => x > 0.02f && x < 0.125f).DefaultIfEmpty(0.055f).Average();

            for (int a = 0; a < around; a++)
            {
                float turn = a * Mathf.PI * 2f / around, radius = radii[a] > 0.02f && radii[a] < 0.125f ? radii[a] : usual;
                Vector3 way = out_ * Mathf.Cos(turn) + side * Mathf.Sin(turn);
                Vector3 centre = middle + axis * (rings[r].at * wide + 0.008f * Mathf.Sin(turn + r * 0.9f));
                spots[r, a] = bone.InverseTransformPoint(centre + way * (radius + rings[r].over));
                least = Mathf.Min(least, radius);
                most = Mathf.Max(most, radius);
            }
        }

        var points = new List<Vector3>();
        var linen = new List<int>();
        var stain = new List<int>();

        void Quad(List<int> to, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f;
            int first = points.Count;
            points.AddRange(turned ? new[] { a, c, b, a, d, c } : new[] { a, b, c, a, c, d });
            to.AddRange(Enumerable.Range(first, 6));
        }

        Vector3 inside = bone.InverseTransformPoint(middle);

        for (int r = 0; r < rings.Length - 1; r++)
        {
            for (int a = 0; a < around; a++)
            {
                int b = (a + 1) % around;
                Vector3 centre = (spots[r, a] + spots[r, b] + spots[r + 1, b] + spots[r + 1, a]) * 0.25f;
                bool bled = r == 3 && a == 1;
                Quad(bled ? stain : linen, spots[r, a], spots[r, b], spots[r + 1, b], spots[r + 1, a], centre - inside);
            }
        }

        // The ends of the knot.
        Vector3 knot = Vector3.Lerp(spots[4, around - 1], spots[4, around - 2], 0.5f), away = (knot - inside).normalized;
        Vector3 down = bone.InverseTransformDirection(axis), across = Vector3.Cross(away, down).normalized;

        foreach (float to in new[] { -0.55f, 0.6f })
        {
            Vector3 way = (down + across * to).normalized, thin = Vector3.Cross(way, away).normalized * 0.009f, lift = away * 0.004f;
            Vector3 tip = knot + way * 0.045f + away * 0.012f;
            Quad(linen, knot - thin + lift, knot + thin + lift, tip + thin * 0.8f, tip - thin * 0.8f, away);
            Quad(linen, knot - thin, knot + thin, tip + thin * 0.8f, tip - thin * 0.8f, -away);
        }

        mesh.Clear();
        mesh.SetVertices(points);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(linen, 0);
        mesh.SetTriangles(stain, 1);
        mesh.SetUVs(0, points.Select(p => Vector2.zero).ToList());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        log.AppendFormat("  {0}: {1} triangles, the limb {2:0.0} to {3:0.0} cm thick from its middle\n", mesh.name, points.Count / 3, least * 100f, most * 100f);
    }

    private static void DressingPreviews(StringBuilder log)
    {
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        Light sun = Object.FindFirstObjectByType<Light>();
        if (sun != null) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();

        foreach (Team team in new[] { Team.AlliedPowers, Team.CentralPowers })
        {
            for (int i = 0; i < 6; i++)
            {
                Soldier man = Soldier.Spawn(team == Team.AlliedPowers ? AlliedSoldier : CentralSoldier, controller, setup.soldierAvatar, log);
                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                man.root.transform.position = new Vector3(i * 4f, 0f, team == Team.AlliedPowers ? 0f : 40f);
                Transform helmet = man.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Helmet") && t.GetComponentInChildren<Renderer>(true) != null);
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Assault, 7, false), man.driver);
                SoldierKit.Bandage(man.root, man.animator, team, i % 3);
                Carry(visuals, man, new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, team) });
                bool aims = i >= 3;
                float from = i % 3 == 1 ? 1f : -1f, high = i % 3 == 2 ? 0.75f : 1.3f;
                shots.Add((() => man.Pose(Vector2.zero, aims, 0f, 0f, null, 0f, HeldStance.Rifle),
                    () => (man.root.transform.position + new Vector3(from * 1.15f, high + 0.15f, 1f), man.root.transform.position + new Vector3(0f, high, 0.05f))));
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        shots[0].Item1();
        Sheet("Builds/soldier-shots", "dressings", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "dressings", 6, shots.ToArray());   // the very first picture comes out in one colour
    }
}
