using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Rain stands in the deeper shell holes, a hand or two deep and without anything
// solid, as far up the sides of the hole as it goes. Own dice, planned last. ShellHoleWater lets it
// run off where the ground is dug. Batch: PuddlesFromCommandLine only takes pictures.
public static partial class MapBuilder
{
    private const string PuddlePath = LayerFolder + "/Shell Hole Water.asset";
    private const int PuddleKinds = 6;
    private const int Puddles = 20;             // on the whole map: the user found more too common
    private const float PuddlesApart = 16f;

    private static void PlacePuddles(Transform root)
    {
        Transform group = new GameObject("Shell Hole Water").transform;
        group.SetParent(root, false);
        group.gameObject.AddComponent<ShellHoleWater>();
        Material water = PuddleMaterial();
        Mesh[] sheets = PuddleMeshes();
        Physics.SyncTransforms();
        var dice = new System.Random(1924);
        var holds = new List<(float deep, Vector2 foot, float level, float low, float reach, float turn)>();
        int wet = 0;

        foreach (Crater hole in craters)
        {
            double more = dice.NextDouble();
            float turn = (float)dice.NextDouble() * 360f;
            Vector2 at = hole.center;

            if (!PlayArea.Contains(at) || NearTrench(at, hole.radius + 0.5f) || NearCanal(at, 1f) || RoadDistance(at) < 1f || !Lowest(hole, out Vector2 foot, out float low))
            {
                continue;
            }

            // As high as the lowest place in its rim lets it stand.
            float level = low + 0.16f + 0.14f * (float)more, reach = 0f;

            if (!Holds(foot, level + 0.12f, hole.radius * 1.15f, ref reach) || !Holds(foot, level, hole.radius * 1.15f, ref reach) || reach < 0.8f
                || SomethingIn(foot, level, reach))
            {
                continue;
            }

            float rim = 0f;
            for (int i = 0; i < 12; i++) rim += GroundAt(at.x + Mathf.Cos(i * Mathf.PI / 6f) * hole.radius, at.y + Mathf.Sin(i * Mathf.PI / 6f) * hole.radius) / 12f;
            holds.Add((rim - low, foot, level, low, reach, turn));
        }

        // Only in the deepest, and never two together.
        holds.Sort((a, b) => b.deep.CompareTo(a.deep));
        var taken = new List<Vector2>();

        foreach ((float deep, Vector2 foot, float level, float low, float reach, float turn) in holds)
        {
            if (wet >= Puddles || taken.Exists(t => (t - foot).sqrMagnitude < PuddlesApart * PuddlesApart))
            {
                continue;
            }

            taken.Add(foot);
            var puddle = new GameObject("Shell Hole Water", typeof(MeshFilter), typeof(MeshRenderer));
            puddle.transform.SetParent(group, false);
            puddle.transform.SetPositionAndRotation(new Vector3(foot.x, level, foot.y), Quaternion.Euler(0f, turn, 0f));
            puddle.transform.localScale = new Vector3(reach, level - low, reach);
            puddle.GetComponent<MeshFilter>().sharedMesh = sheets[wet % PuddleKinds];
            MeshRenderer look = puddle.GetComponent<MeshRenderer>();
            look.sharedMaterial = water;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wet++;
        }

        report.AppendLine("Shell holes: water in " + wet + " of " + holds.Count + " that hold it, " + (holds.Count > 0 ? holds[0].deep : 0f).ToString("0.0") + " m deep at most");
    }

    private static bool Lowest(Crater hole, out Vector2 foot, out float low)
    {
        foot = hole.center;
        low = float.MaxValue;

        for (float x = -0.6f; x <= 0.6f; x += 0.15f)
        {
            for (float z = -0.6f; z <= 0.6f; z += 0.15f)
            {
                Vector2 p = hole.center + new Vector2(x, z) * hole.radius;
                float ground = GroundAt(p.x, p.y);
                if (ground < low) (low, foot) = (ground, p);
            }
        }

        return low < float.MaxValue;
    }

    // The ground is over the water all round before the hole ends, and stays so for as
    // far as the sheet goes. reach: how far out it is wet.
    private static bool Holds(Vector2 foot, float level, float most, ref float reach)
    {
        reach = 0f;

        for (int i = 0; i < 24; i++)
        {
            var way = new Vector2(Mathf.Cos(i * Mathf.PI / 12f), Mathf.Sin(i * Mathf.PI / 12f));
            float r = 0.1f;
            while (r < most && GroundAt(foot.x + way.x * r, foot.y + way.y * r) <= level) r += 0.1f;
            if (r >= most) return false;
            reach = Mathf.Max(reach, r);
        }

        for (int i = 0; i < 24; i++)
        {
            var way = new Vector2(Mathf.Cos(i * Mathf.PI / 12f), Mathf.Sin(i * Mathf.PI / 12f));
            bool dry = false;

            for (float r = 0.1f; r <= reach + 0.3f; r += 0.1f)
            {
                bool under = GroundAt(foot.x + way.x * r, foot.y + way.y * r) <= level;
                if (dry && under) return false;
                dry |= !under;
            }
        }

        return true;
    }

    // A few outlines, a metre each way and a metre deep: uneven at the edge, which goes
    // down to the side of the hole there. All of it shines like the flat of the water.
    private static Mesh[] PuddleMeshes()
    {
        var there = new Dictionary<string, Mesh>();
        foreach (Object one in AssetDatabase.LoadAllAssetsAtPath(PuddlePath)) if (one is Mesh known) there[known.name] = known;
        var all = new Mesh[PuddleKinds];
        const int sides = 22;

        for (int kind = 0; kind < PuddleKinds; kind++)
        {
            string name = "Shell Hole Water " + (kind + 1);
            bool made = there.TryGetValue(name, out Mesh mesh);
            if (!made) mesh = new Mesh { name = name };
            var points = new Vector3[sides * 2 + 1];
            var up = new Vector3[points.Length];
            var paint = new Vector2[points.Length];
            var corners = new List<int>();

            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float wide = Mathf.Lerp(0.62f, 1.02f, Mathf.PerlinNoise(kind * 7.3f + 1.3f + way.x * 1.1f, kind * 3.1f + 2.7f + way.z * 1.1f) * 0.8f + Mathf.PerlinNoise(kind * 5.7f + way.x * 3.4f, 9.1f + way.z * 3.4f) * 0.3f);
                points[1 + i] = way * wide * 0.7f;
                points[1 + sides + i] = way * wide + Vector3.down * (Mathf.Max(0f, 1f - wide * wide) + 0.05f);
                int next = (i + 1) % sides;
                corners.AddRange(new[] { 0, 1 + i, 1 + next, 1 + i, 1 + sides + i, 1 + sides + next, 1 + i, 1 + sides + next, 1 + next });
            }

            for (int i = 0; i < points.Length; i++)
            {
                up[i] = Vector3.up;
                paint[i] = new Vector2(points[i].x, points[i].z);
            }

            mesh.Clear();
            mesh.vertices = points;
            mesh.normals = up;
            mesh.uv = paint;
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            all[kind] = mesh;

            if (made) EditorUtility.SetDirty(mesh);
            else if (AssetDatabase.LoadMainAssetAtPath(PuddlePath) == null) AssetDatabase.CreateAsset(mesh, PuddlePath);
            else AssetDatabase.AddObjectToAsset(mesh, PuddlePath);
        }

        return all;
    }

    // Muddy, with the sky in it. Set only when first made: after that it is yours to tune.
    private static Material PuddleMaterial()
    {
        const string path = LayerFolder + "/Shell Hole Water.mat";
        Material water = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (water == null)
        {
            water = new Material(Shader.Find("Wire/ShellHoleWater"));
            AssetDatabase.CreateAsset(water, path);
        }

        return water;
    }

    private static bool SomethingIn(Vector2 foot, float level, float reach)
    {
        foreach (Collider other in Physics.OverlapSphere(new Vector3(foot.x, level + 0.2f, foot.y), reach * 0.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!(other is TerrainCollider)) return true;
        }

        return false;
    }

    // Only to look at them: put in the open scene, nothing of it saved.
    public static void PuddlesFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        Transform root = GameObject.Find("Map (generated)").transform;
        Transform old = root.Find("Shell Hole Water");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        PlacePuddles(root);
        Debug.Log(report.ToString());
        string folder = Path.GetFullPath("Builds/map-shots");
        var seen = new List<Vector3>();
        int shot = 0;

        foreach (Transform piece in root.Find("Shell Hole Water"))
        {
            if (seen.Exists(s => (s - piece.position).sqrMagnitude < 2500f) || shot >= 8) continue;
            seen.Add(piece.position);
            Vector3 eye = piece.position + new Vector3(2.6f, 0f, 3.4f * Mathf.Sign(piece.position.z)) * Mathf.Max(1f, piece.localScale.x * 0.7f);
            eye.y = GroundAt(eye.x, eye.z) + 1.65f;
            Shoot(folder, "puddles-" + ++shot, eye, Quaternion.LookRotation(piece.position - eye), 0f);
        }
    }
}
