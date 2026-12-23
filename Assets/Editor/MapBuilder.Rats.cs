using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Rats (RatRun), in the spawn trenches only, where the men live: runs of a few metres along
// the foot of the boards, where nothing stands before them. No dice, planned last.
// Batch: RatsFromCommandLine only takes pictures.
public static partial class MapBuilder
{
    private const string RatFur = "Assets/Prefabs/Trench/Rat.mat";
    private const int RatRunsASide = 2;     // the user wants few
    private const float RatRunsApart = 48f;
    private const float RatOff = 0.13f;     // from the boards

    private static void PlaceRats(Transform root)
    {
        Transform group = new GameObject("Rats").transform;
        group.SetParent(root, false);
        Material fur = AssetDatabase.LoadAssetAtPath<Material>(RatFur);

        if (fur == null)
        {
            fur = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fur.SetColor("_BaseColor", new Color(0.15f, 0.125f, 0.105f));
            fur.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(fur, RatFur);
        }

        Physics.SyncTransforms();
        int runs = 0;
        float metres = 0f;

        foreach (int side in new[] { 1, -1 })
        {
            int here = 0;
            float next = SpawnWestX + 34f;

            for (int n = 0; next < SpawnEastX - 6f && here < RatRunsASide; n++)
            {
                List<Vector3> path = RatPath(next, side, n % 2 == 0 ? -side : side, out Vector3 wall, out float to);

                if (path == null)
                {
                    path = RatPath(next, side, n % 2 == 0 ? side : -side, out wall, out to);
                }

                if (path == null)
                {
                    next += 1.5f;
                    continue;
                }

                var run = new GameObject("Rat Run").AddComponent<RatRun>();
                run.transform.SetParent(group, false);
                run.path = path.ToArray();
                run.wall = wall;
                run.fur = fur;
                here++;
                runs++;
                for (int i = 1; i < path.Count; i++) metres += Vector3.Distance(path[i - 1], path[i]);
                next = to + RatRunsApart;
            }
        }

        report.AppendLine("Rats: " + runs + " runs in the spawn trenches, " + metres.ToString("0") + " m");
    }

    // From x on along one wall of the spawn trench, as far as it goes with nothing before it.
    private static List<Vector3> RatPath(float x, int side, int ahead, out Vector3 wall, out float to)
    {
        const float step = 0.3f;
        const int least = 14, most = 24;
        var path = new List<Vector3>();
        var way = new Vector3(0f, 0f, ahead);
        wall = way;
        to = x;

        for (; path.Count < most && to < SpawnEastX - 3f; to += step)
        {
            float z = (SpawnZ + SpawnLineRear(to)) * side;
            var from = new Vector3(to, GroundAt(to, z) + 0.16f, z);

            if (!Physics.Raycast(from, way, out RaycastHit hit, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<TrenchBoards>() == null || Vector3.Dot(hit.normal, -way) < 0.8f)
            {
                break;
            }

            Vector3 at = hit.point - way * RatOff;
            at.y = GroundAt(at.x, at.z);

            if (path.Count > 0 && (Mathf.Abs(at.z - path[path.Count - 1].z) > 0.12f || Mathf.Abs(at.y - path[path.Count - 1].y) > 0.08f)
                || Physics.CheckSphere(at + new Vector3(0f, 0.14f, 0f) - way * 0.03f, 0.075f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                break;
            }

            path.Add(at);
        }

        return path.Count >= least ? path : null;
    }

    // Only to look at them: put in the open scene, nothing of it saved.
    public static void RatsFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        Transform root = GameObject.Find("Map (generated)").transform;
        Transform old = root.Find("Rats");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        PlaceRats(root);
        Debug.Log(report.ToString());
        string folder = Path.GetFullPath("Builds/map-shots");
        RatRun[] all = root.Find("Rats").GetComponentsInChildren<RatRun>();

        for (int i = 0; i < 8 && i < all.Length; i++)
        {
            RatRun run = all[i * all.Length / Mathf.Min(8, all.Length)];
            float share = i % 4 == 0 ? 0.02f : 0.35f;
            run.Preview(share);
            Vector3 at = run.path[Mathf.RoundToInt(share * (run.path.Length - 1))];
            Vector3 eye = at - run.wall * (i % 2 == 0 ? 0.9f : 1.7f) + Vector3.up * (i % 2 == 0 ? 0.55f : 1.6f) + Vector3.right * 0.5f;
            Shoot(folder, "rat-" + (i + 1), eye, Quaternion.LookRotation(at + Vector3.up * 0.05f - eye), 0f);
        }
    }
}
