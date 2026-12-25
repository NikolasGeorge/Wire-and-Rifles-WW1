using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The Flame Trooper's cloak that blends in (OctopusCloak): its material, and where each corner
// of the cloth lies as he stands (UV 3), so that the pattern stays on it. Part of
// SetUpEliteWear; OctopusFromCommandLine does only this and renders octopus.png on the real map
// (nothing of the map is saved).
public static partial class SoldierAnimationSetup
{
    private const string OctopusPath = "Assets/Data/Weapons/Octopus Cloth.mat";

    private const int OctopusLook = 1;

    // By number in octopus-looks.png. The first is what the user found "a bit sci fi": a pane of
    // glass. The others stay cloth: its folds, seams and scorched hem are seen all the time.
    private static readonly (float strength, float blur, float small, float large, float soft, float rim, float uneven, float fold, float keep, float own, float light, float edge)[] OctopusLooks =
    {
        (0.94f, 1.4f, 20f, 7f, 0.09f, 0.45f, 0.06f, 0.36f, 0f, 0f, 0f, 0f),
        (0.92f, 1.6f, 20f, 7f, 0.4f, 0f, 0.08f, 0.7f, 1f, 0f, 0.85f, 0.45f), // more of his shape, the user's wish
        (0.92f, 3.4f, 16f, 6f, 0.4f, 0f, 0.13f, 0.75f, 0.75f, 0f, 0f, 0f),
        (0.92f, 3.4f, 14f, 6f, 0.4f, 0f, 0.13f, 0.75f, 0.75f, 0.28f, 0f, 0f),
        (0.95f, 3.2f, 7.5f, 4f, 0.4f, 0f, 0.24f, 0.75f, 0.8f, 0.12f, 0f, 0f),
        (0.66f, 3.4f, 14f, 6f, 0.5f, 0f, 0.1f, 0.75f, 0.8f, 0f, 0f, 0f),
    };

    private static void Look(Material cloth, int number)
    {
        var look = OctopusLooks[number];
        foreach ((string name, float value) in new[] { ("_Strength", look.strength), ("_Blur", look.blur), ("_Small", look.small), ("_Large", look.large), ("_Soft", look.soft), ("_Rim", look.rim), ("_Uneven", look.uneven), ("_Fold", look.fold), ("_Keep", look.keep), ("_Own", look.own), ("_Light", look.light), ("_Edge", look.edge) }) cloth.SetFloat(name, value);
    }

    private static void SetUpOctopus(SoldierKit kit, Avatar avatar, AnimatorController controller, System.Text.StringBuilder log)
    {
        Material look = AssetDatabase.LoadAssetAtPath<Material>(OctopusPath);

        if (look == null)
        {
            look = new Material(Shader.Find("Wire and Warfare/Octopus Cloth"));
            AssetDatabase.CreateAsset(look, OctopusPath);
        }

        Look(look, OctopusLook);
        EditorUtility.SetDirty(look);
        kit.octopus = look;
        EditorUtility.SetDirty(kit);

        foreach (bool allied in new[] { true, false })
        {
            Soldier man = FlameTrooper(allied, controller, avatar, log);

            foreach (Renderer part in FireClothOf(man))
            {
                Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh;
                // The cloak's is made in his own metres, the hood's in the axes of what it hangs on.
                Matrix4x4 his = part is SkinnedMeshRenderer ? Matrix4x4.identity : part.transform.localToWorldMatrix;
                mesh.SetUVs(3, mesh.vertices.Select(v => his.MultiplyPoint3x4(v)).ToList());
                EditorUtility.SetDirty(mesh);
                log.AppendFormat("  {0} {1}: {2} corners, {3}\n", allied ? "Eng" : "Ger", mesh.name, mesh.vertexCount, his == Matrix4x4.identity ? mesh.bounds.size.ToString("0.00") : part.bounds.size.ToString("0.00"));
            }

            Object.DestroyImmediate(man.root);
        }

        AssetDatabase.SaveAssets();
    }

    private static IEnumerable<Renderer> FireClothOf(Soldier man) => man.root.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains(SoldierKit.BlendsIn) && !t.name.EndsWith("_Far")).SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).Distinct();

    private static Soldier FlameTrooper(bool allied, AnimatorController controller, Avatar avatar, System.Text.StringBuilder log)
    {
        Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
        Soldier man = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
        Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
        SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Engineer, 11, true), man.driver);
        SoldierKit.FitMask(man.root, helmet, team, man.root, () => true);
        SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteKind.FlameTrooper, man.driver);
        WornMask face = man.root.GetComponent<WornMask>();
        face.mask.SetActive(true);
        face.Settle();
        man.driver.SetPrimary(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath).GetWorld(WeaponId.Flamethrower, team));
        foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        return man;
    }

    // Down: open ground, the wood, boards, a house, sandbags. Across, from behind: his own
    // colours, half way, all of it, the first and the last again from 8 m; then from before.
    public static void OctopusFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Octopus]\n");
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpOctopus(AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath), avatar, controller, log);

        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        Physics.SyncTransforms();
        GameObject bags = Object.FindObjectsByType<Transform>().Where(t => t.name.StartsWith("Prop_Sandbag_Wall_01")).OrderBy(t => (t.position - new Vector3(45f, 0f, 200f)).sqrMagnitude).First().gameObject;
        Vector3 bag = bags.GetComponentInChildren<Renderer>().bounds.center;
        var places = new (string name, Vector3 at, Vector3 against, bool allied)[]
        {
            ("open ground", new Vector3(40f, 0f, 84f), Vector3.zero, true),
            ("the wood", new Vector3(-24f, 0f, 72f), Vector3.zero, false),
            ("boards", new Vector3(47.4f, 0f, 238f), Vector3.forward, true),
            ("a house", new Vector3(-8f, 0f, 1f), Vector3.forward, false),
            ("sandbags", bag - bags.transform.forward * 2.5f, bags.transform.forward, true),
        };

        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        var looks = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (var place in places)
        {
            Vector3 feet = Ground(place.at + Vector3.up * 1.5f), back = place.against;

            if (back != Vector3.zero)
            {
                if (Physics.Raycast(feet + Vector3.up * 0.55f, back, out RaycastHit wall, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) feet = Ground(wall.point - back * 0.5f + Vector3.up * 0.3f);
                log.AppendFormat("  {0}: against {1}\n", place.name, wall.collider != null ? wall.collider.name : "nothing");
            }
            else back = Vector3.forward;

            Soldier man = FlameTrooper(place.allied, controller, avatar, log);
            OctopusCloak cloak = man.root.GetComponentInChildren<OctopusCloak>();
            Vector3 middle = feet + Vector3.up * 0.75f;

            Vector3 From(float far)
            {
                foreach (float turn in new[] { 20f, -20f, 50f, -50f, 70f, -70f, 80f, -80f, 0f })
                {
                    Vector3 eye = middle - Quaternion.Euler(0f, turn, 0f) * back * far + Vector3.up * (far > 5f ? 0.9f : 0.75f);
                    if (!Physics.Linecast(middle + (eye - middle).normalized * 0.7f, eye) && !Physics.CheckSphere(eye, 0.2f)) return eye;
                }

                return middle - back * 2.6f + Vector3.up * 0.7f;
            }

            Vector3 near = From(2.9f), afar = From(8f);

            foreach ((float much, bool far, bool front) in new[] { (0f, false, false), (0.5f, false, false), (1f, false, false), (0f, true, false), (1f, true, false), (1f, false, true) })
            {
                System.Action pose = () =>
                {
                    man.Pose(Vector2.zero, false, 1f, 0f, null, 0f, HeldStance.Rifle);
                    man.root.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(front ? -back : Quaternion.Euler(0f, 25f, 0f) * back));
                    foreach (WornCloak worn in man.root.GetComponentsInChildren<WornCloak>()) worn.Settle(Vector3.zero, 0f);
                    cloak.ShowAtOnce(much, far ? afar : near);
                };
                shots.Add((pose, () => (far ? afar : near, middle)));
                if (front || much < 1f) continue;

                for (int i = 0; i < OctopusLooks.Length; i++)
                {
                    int number = i;
                    looks.Add((() => { foreach (Renderer part in FireClothOf(man)) foreach (Material cloth in part.sharedMaterials) Look(cloth, number); pose(); }, () => (far ? afar : near, middle)));
                }
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        for (int i = 0; i < 2; i++) Sheet("Builds/soldier-shots", "octopus", 6, shots.ToArray(), 440, 420);
        Sheet("Builds/soldier-shots", "octopus-looks", OctopusLooks.Length, looks.ToArray(), 440, 420);
        Debug.Log(log.ToString());
        Finished();

        Vector3 Ground(Vector3 over) => Physics.Raycast(new Vector3(over.x, Mathf.Max(over.y, Terrain.activeTerrain.SampleHeight(over) + Terrain.activeTerrain.transform.position.y + 0.8f), over.z), Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : over;
    }
}
