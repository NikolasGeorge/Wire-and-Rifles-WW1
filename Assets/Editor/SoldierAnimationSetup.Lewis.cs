using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Lewis gun, both sides' LMG: the WW1 pack's model, with the two legs of its
// bipod cut loose from the clamp so that they fold back under the barrel. Batch:
// SoldierAnimationSetup.SetUpLewisFromCommandLine puts it in everyone's hands and
// leaves every other gun exactly as it is; renders Builds/soldier-shots/lmg-hip.png,
// lmg-aim.png, reload-fp.png and reload-world.png.
public static partial class SoldierAnimationSetup
{
    public const string LewisPath = EquipmentFolder + "/LewisGun.prefab";
    private const string LewisMeshes = EquipmentFolder + "/LewisGun.asset";
    private const string LewisSource = Ww1 + "Weapons/Wep_Mg_Lewis_01.prefab";
    private const string LewisMagazine = "Wep_Mg_Lewis_Magazine_01";
    private const string LewisLeg = "Lewis_Bipod_"; // Left, Right

    // Folded: back along the barrel, and together.
    private const float LegFold = 85f;
    private const float LegSplay = 25f;
    private static readonly Vector3 LegHinge = new Vector3(0.016f, -0.058f, 0.394f);

    // Made once: delete the prefab to have it made again.
    public static GameObject LewisGun()
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(LewisPath);
        if (made != null) return made;

        GameObject gun = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(LewisSource));
        gun.name = "LewisGun";
        gun.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        LODGroup group = gun.GetComponent<LODGroup>();
        LOD[] levels = group.GetLODs();
        var meshes = new List<Mesh>();
        var log = new StringBuilder("[Lewis] bipod triangles, clamp / left / right:");

        for (int level = 0; level < levels.Length; level++)
        {
            MeshFilter bipod = levels[level].renderers.Select(r => r.GetComponent<MeshFilter>()).First(f => f.name.Contains("_Bipods_"));
            Mesh whole = bipod.sharedMesh;
            Vector3[] at = whole.vertices.Select(v => bipod.transform.TransformPoint(v)).ToArray();
            Vector3[] normals = whole.normals.Select(n => bipod.transform.TransformDirection(n)).ToArray();
            Vector2[] uv = whole.uv;
            int[] triangles = whole.triangles;

            // Pieces that hang together (vertices at one spot count as one).
            var spots = new Dictionary<Vector3Int, int>();
            int[] piece = new int[at.Length];

            for (int i = 0; i < at.Length; i++)
            {
                Vector3Int spot = Vector3Int.RoundToInt(at[i] * 20000f);
                if (!spots.TryGetValue(spot, out int first)) spots[spot] = first = i;
                piece[i] = first;
            }

            int Root(int i)
            {
                while (piece[i] != i) i = piece[i] = piece[piece[i]];
                return i;
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                piece[Root(triangles[i + 1])] = Root(triangles[i]);
                piece[Root(triangles[i + 2])] = Root(triangles[i]);
            }

            // A leg and what is on it hang below the barrel; the clamp goes round it.
            var side = Enumerable.Range(0, at.Length).GroupBy(Root).ToDictionary(g => g.Key,
                g => g.Max(i => at[i].y) > -0.045f ? 0 : g.Average(i => at[i].x) < 0f ? 1 : 2);
            var renderers = levels[level].renderers.ToList();

            Mesh Cut(string name, int which, Vector3 hinge)
            {
                int[] used = Enumerable.Range(0, at.Length).Where(i => side[Root(i)] == which).ToArray();
                var place = new int[at.Length];
                for (int i = 0; i < used.Length; i++) place[used[i]] = i;
                var mesh = new Mesh { name = name };
                mesh.vertices = used.Select(i => at[i] - hinge).ToArray();
                mesh.normals = used.Select(i => normals[i]).ToArray();
                mesh.uv = used.Select(i => uv[i]).ToArray();
                mesh.triangles = Enumerable.Range(0, triangles.Length / 3).Where(t => side[Root(triangles[t * 3])] == which)
                    .SelectMany(t => new[] { place[triangles[t * 3]], place[triangles[t * 3 + 1]], place[triangles[t * 3 + 2]] }).ToArray();
                mesh.RecalculateBounds();
                meshes.Add(mesh);
                log.Append(which == 0 ? "  LOD" + level + " " : "/").Append(mesh.triangles.Length / 3);
                return mesh;
            }

            Material paint = bipod.GetComponent<Renderer>().sharedMaterial;
            Transform on = bipod.transform.parent;
            bipod.sharedMesh = Cut("Clamp" + level, 0, Vector3.zero);
            bipod.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            foreach (bool left in new[] { true, false })
            {
                string name = LewisLeg + (left ? "Left" : "Right") + "_LOD" + level;
                Vector3 hinge = Vector3.Scale(LegHinge, new Vector3(left ? -1f : 1f, 1f, 1f));
                var leg = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                leg.transform.SetParent(on, false);
                leg.transform.SetPositionAndRotation(hinge, Quaternion.Euler(LegFold, 0f, 0f) * Quaternion.Euler(0f, 0f, left ? LegSplay : -LegSplay));
                leg.GetComponent<MeshFilter>().sharedMesh = Cut(name, left ? 1 : 2, hinge);
                leg.GetComponent<MeshRenderer>().sharedMaterial = paint;
                renderers.Add(leg.GetComponent<MeshRenderer>());
            }

            levels[level].renderers = renderers.ToArray();
        }

        group.SetLODs(levels);
        AssetDatabase.CreateAsset(meshes[0], LewisMeshes);
        foreach (Mesh mesh in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(mesh, LewisMeshes);
        AssetDatabase.SaveAssets();
        foreach (Collider solid in gun.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(solid);
        made = PrefabUtility.SaveAsPrefabAsset(gun, LewisPath);
        Object.DestroyImmediate(gun);
        Debug.Log(log.ToString());
        return made;
    }

    // Its trigger is found like every other gun's; this is what else moves.
    private static void LewisParts(WeaponVisuals.HandGrips g, Transform model, List<WeaponVisuals.MovingPart> moving)
    {
        foreach (bool left in new[] { true, false })
        {
            string name = LewisLeg + (left ? "Left" : "Right");
            Transform leg = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name + "_LOD0");
            if (leg == null) continue;
            moving.Add(new WeaponVisuals.MovingPart { name = name, move = WeaponVisuals.PartMove.Leg, degrees = LegFold, splay = left ? -LegSplay : LegSplay, pivot = model.InverseTransformPoint(leg.position) });
        }
    }

    public static void SetUpLewisFromCommandLine()
    {
        var log = new StringBuilder("[Lewis]\n");
        LewisGun();
        log.Append(WeaponModelSetup.SetUp(false));
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals before = Object.Instantiate(visuals);
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        BoltActionRifle rifle = player.GetComponent<BoltActionRifle>();
        Soldier soldier = Soldier.Spawn(AlliedSoldier, AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath), player.GetComponent<PlayerNetworkSetup>().soldierAvatar, log);
        AimHands hands = FitWeapons(visuals, soldier, false, log);
        FitFirstPersonGrips(visuals, hands, log);
        FitReloads(visuals, rifle, log);

        // Every other gun stays as it was fitted.
        visuals.defaultGrips = before.defaultGrips;
        visuals.models = visuals.models.Select(e => e.weapon == WeaponId.Lmg ? e : before.models.First(b => b.weapon == e.weapon)).ToArray();
        visuals.worldWeapons = visuals.worldWeapons.Select(e => e.weapon == WeaponId.Lmg ? e : before.worldWeapons.First(b => b.weapon == e.weapon && b.team == e.team)).ToArray();
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        Object.DestroyImmediate(soldier.root);
        ReloadPreviews(visuals, rifle, log, false, WeaponId.Lmg);
        Debug.Log(log.ToString());
    }
}
