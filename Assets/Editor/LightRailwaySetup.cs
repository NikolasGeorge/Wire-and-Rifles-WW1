using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The pieces of a trench railway, 60 cm between the rails, as both sides laid them
// up to the front: a length of track, its torn end, a flat wagon and a tipper.
// Made once (Assets/Prefabs/Trench/Rail_*; delete a prefab to have it made again).
// Track has no solid part: nobody trips over it. The map lays it (MapBuilder.
// LightRailway.cs).
public static class LightRailwaySetup
{
    public const float TrackLength = 1.2f;
    private const float Gauge = 0.3f;       // from the middle to a rail
    private const float RailTop = 0.095f;

    public static void SetUp()
    {
        Make("Rail_Track_01", null, () => (Track(TrackLength), null));
        Make("Rail_End_01", null, () => (TornEnd(), null));
        Make("Rail_Wagon_01", new Bounds(new Vector3(0f, 0.28f, 0f), new Vector3(1f, 0.33f, 1.86f)), () => (Chassis(true), Deck()));
        Make("Rail_Tipper_01", new Bounds(new Vector3(0f, 0.55f, 0f), new Vector3(0.92f, 0.86f, 1.36f)), () => (Tipper(), null));
    }

    // solid: a little smaller than what is seen.
    private static void Make(string name, Bounds? solid, System.Func<(Mesh iron, Mesh wood)> model)
    {
        string path = TrenchKitSetup.Folder + "/" + name + ".prefab", meshes = TrenchKitSetup.Folder + "/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        (Mesh iron, Mesh wood) = model();
        iron.name = name;
        AssetDatabase.DeleteAsset(meshes);
        AssetDatabase.CreateAsset(iron, meshes);
        var root = new GameObject(name);
        var skins = new List<Renderer> { Part(root, "Iron", iron, TrenchKitSetup.RoofIron()) };

        if (wood != null)
        {
            wood.name = name + " Wood";
            AssetDatabase.AddObjectToAsset(wood, meshes);
            skins.Add(Part(root, "Wood", wood, TrenchKitSetup.OldWood()));
        }

        if (solid.HasValue)
        {
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = solid.Value.center;
            box.size = solid.Value.size;
        }

        LODGroup group = root.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(solid.HasValue ? 0.022f : 0.03f, skins.ToArray()) });
        group.RecalculateBounds();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    private static Renderer Part(GameObject root, string name, Mesh mesh, Material paint)
    {
        var part = new GameObject(name);
        part.transform.SetParent(root.transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer skin = part.AddComponent<MeshRenderer>();
        skin.sharedMaterial = paint;
        return skin;
    }

    private static Bounds Box(float x, float y, float z, float toX, float toY, float toZ)
    {
        var box = new Bounds();
        box.SetMinMax(new Vector3(x, y, z), new Vector3(toX, toY, toZ));
        return box;
    }

    private static CombineInstance At(Mesh mesh, Matrix4x4 at) => new CombineInstance { mesh = mesh, transform = at };

    private static Mesh Together(params CombineInstance[] parts)
    {
        var mesh = new Mesh();
        mesh.CombineMeshes(parts, true, true);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Foot and head of a rail along z.
    private static IEnumerable<Bounds> Rail(float x, float from, float to)
    {
        yield return Box(x - 0.045f, 0.03f, from, x + 0.045f, 0.045f, to);
        yield return Box(x - 0.012f, 0.045f, from, x + 0.012f, 0.075f, to);
        yield return Box(x - 0.022f, 0.075f, from, x + 0.022f, RailTop, to);
    }

    private static IEnumerable<Bounds> Sleeper(float z) { yield return Box(-0.46f, 0f, z - 0.065f, 0.46f, 0.034f, z + 0.065f); }

    private static Mesh Track(float length)
    {
        float half = length * 0.5f - 0.006f;    // the joint
        return TrenchKitSetup.Core(Rail(-Gauge, -half, half).Concat(Rail(Gauge, -half, half)).Concat(Sleeper(-length * 0.25f)).Concat(Sleeper(length * 0.25f)).ToList(), Vector2.zero);
    }

    // Where a shell has cut it: one rail bent up, the other short, a sleeper askew.
    private static Mesh TornEnd()
    {
        var parts = new List<CombineInstance>
        {
            At(TrenchKitSetup.Core(Rail(-Gauge, -0.6f, -0.1f).Concat(Rail(Gauge, -0.6f, 0.15f)).Concat(Sleeper(-0.3f)).ToList(), Vector2.zero), Matrix4x4.identity),
            At(TrenchKitSetup.Core(Sleeper(0f).ToList(), Vector2.zero), Matrix4x4.TRS(new Vector3(0.16f, 0.01f, 0.34f), Quaternion.Euler(4f, 28f, -5f), Vector3.one))
        };

        // On from where the left one breaks, ever steeper.
        Vector3 at = new Vector3(-Gauge, 0f, -0.1f);
        float up = 0f, aside = 0f;
        Mesh length = TrenchKitSetup.Core(Rail(0f, 0f, 0.24f).ToList(), Vector2.zero);

        for (int i = 0; i < 4; i++)
        {
            up += 15f;
            aside -= 9f;
            Quaternion turn = Quaternion.Euler(-up, aside, 0f);
            parts.Add(At(length, Matrix4x4.TRS(at, turn, Vector3.one)));
            at += turn * new Vector3(0f, 0f, 0.225f);
        }

        return Together(parts.ToArray());
    }

    private static Mesh Chassis(bool stakes)
    {
        var boxes = new List<Bounds>
        {
            Box(-0.34f, 0.32f, -0.95f, -0.26f, 0.41f, 0.95f), Box(0.26f, 0.32f, -0.95f, 0.34f, 0.41f, 0.95f),
            Box(-0.26f, 0.32f, -0.95f, 0.26f, 0.41f, -0.87f), Box(-0.26f, 0.32f, 0.87f, 0.26f, 0.41f, 0.95f),
            Box(-0.06f, 0.33f, 0.95f, 0.06f, 0.4f, 1.06f), Box(-0.06f, 0.33f, -1.06f, 0.06f, 0.4f, -0.95f),
            Box(-0.4f, 0.22f, -0.5f, 0.4f, 0.27f, -0.45f), Box(-0.4f, 0.22f, 0.45f, 0.4f, 0.27f, 0.5f),        // axles
            Box(-0.37f, 0.2f, -0.56f, -0.345f, 0.34f, -0.39f), Box(0.345f, 0.2f, -0.56f, 0.37f, 0.34f, -0.39f), // and what they turn in
            Box(-0.37f, 0.2f, 0.39f, -0.345f, 0.34f, 0.56f), Box(0.345f, 0.2f, 0.39f, 0.37f, 0.34f, 0.56f)
        };

        if (stakes)
        {
            foreach (float x in new[] { -0.52f, 0.49f }) foreach (float z in new[] { -0.9f, 0.86f }) boxes.Add(Box(x, 0.36f, z, x + 0.035f, 0.86f, z + 0.04f));
        }

        var parts = new List<CombineInstance> { At(TrenchKitSetup.Core(boxes, Vector2.zero), Matrix4x4.identity) };
        Mesh wheel = Wheel(0.15f, 0.055f);
        foreach (float x in new[] { -Gauge, Gauge }) foreach (float z in new[] { -0.475f, 0.475f }) parts.Add(At(wheel, Matrix4x4.Translate(new Vector3(x, RailTop + 0.15f, z))));
        return Together(parts.ToArray());
    }

    // Boards across it, not all alike.
    private static Mesh Deck()
    {
        var boxes = new List<Bounds>();
        float[] ends = { 0.53f, 0.55f, 0.52f, 0.55f, 0.54f, 0.5f, 0.55f, 0.53f };
        for (int i = 0; i < 8; i++) boxes.Add(Box(-ends[(i + 3) % 8], 0.41f, -0.97f + i * 0.243f, ends[i], 0.452f, -0.97f + i * 0.243f + 0.23f));
        MeshFilter board = AssetDatabase.LoadAssetAtPath<GameObject>(TrenchKitSetup.Folder + "/Trench_Timber_Old_01.prefab").GetComponentInChildren<MeshFilter>();
        Vector2[] colours = board.sharedMesh.uv;
        return TrenchKitSetup.Core(boxes, colours[colours.Length / 2]);
    }

    private static Mesh Tipper()
    {
        const float top = 1.06f, foot = 0.47f, wide = 0.54f, narrow = 0.15f, along = 0.72f, thick = 0.03f;
        var points = new List<Vector3>();
        Vector3 middle = new Vector3(0f, 0.8f, 0f);

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool outside)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a), away = (a + b + c + d) * 0.25f - middle;
            if (Vector3.Dot(normal, away) > 0f != outside) (b, d) = (d, b);
            points.AddRange(new[] { a, b, c, a, c, d });
        }

        foreach (bool outside in new[] { true, false })
        {
            float t = outside ? 0f : thick, w = wide - t, n = narrow - t * 0.5f, l = along - t, f = foot + t * 2f;

            foreach (float x in new[] { -1f, 1f })
            {
                Face(new Vector3(x * w, top, -l), new Vector3(x * w, top, l), new Vector3(x * n, f, l), new Vector3(x * n, f, -l), outside);
                Face(new Vector3(-w, top, x * l), new Vector3(w, top, x * l), new Vector3(n, f, x * l), new Vector3(-n, f, x * l), outside);
            }

            Face(new Vector3(-n, f, -l), new Vector3(n, f, -l), new Vector3(n, f, l), new Vector3(-n, f, l), outside);
        }

        // Its rim, a little proud of it, and the two cradles it hangs in.
        var frame = new List<Bounds>
        {
            Box(-wide - 0.02f, top - 0.03f, -along - 0.02f, -wide + thick, top + 0.015f, along + 0.02f), Box(wide - thick, top - 0.03f, -along - 0.02f, wide + 0.02f, top + 0.015f, along + 0.02f),
            Box(-wide + thick, top - 0.03f, -along - 0.02f, wide - thick, top + 0.015f, -along + thick), Box(-wide + thick, top - 0.03f, along - thick, wide - thick, top + 0.015f, along + 0.02f),
            Box(-0.22f, 0.4f, -0.84f, 0.22f, 0.47f, -0.74f), Box(-0.22f, 0.4f, 0.74f, 0.22f, 0.47f, 0.84f),
            Box(-0.05f, 0.47f, -0.8f, 0.05f, 0.8f, -0.74f), Box(-0.05f, 0.47f, 0.74f, 0.05f, 0.8f, 0.8f)
        };

        var shell = new Mesh();
        shell.SetVertices(points);
        shell.SetUVs(0, points.Select(p => Vector2.zero).ToList());
        shell.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
        shell.RecalculateNormals();
        return Together(At(shell, Matrix4x4.identity), At(TrenchKitSetup.Core(frame, Vector2.zero), Matrix4x4.identity), At(Chassis(false), Matrix4x4.identity));
    }

    // Eight-sided, turning about x, with a hub.
    private static Mesh Wheel(float radius, float width)
    {
        var points = new List<Vector3>();
        const int sides = 8;

        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 one = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * radius, two = new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b)) * radius, off = new Vector3(width * 0.5f, 0f, 0f);
            points.AddRange(new[] { one - off, one + off, two + off, one - off, two + off, two - off });
            points.AddRange(new[] { off * 0.6f, two + off, one + off, off * -0.6f, one - off, two - off });
        }

        for (int i = 0; i < points.Count; i += 3)
        {
            // Seen from outside: away from the axle, or along it.
            Vector3 normal = Vector3.Cross(points[i + 1] - points[i], points[i + 2] - points[i]), middle = (points[i] + points[i + 1] + points[i + 2]) / 3f;
            bool rim = Mathf.Abs(normal.x) < normal.magnitude * 0.5f;
            if (Vector3.Dot(normal, rim ? new Vector3(0f, middle.y, middle.z) : new Vector3(middle.x, 0f, 0f)) < 0f) (points[i + 1], points[i + 2]) = (points[i + 2], points[i + 1]);
        }

        var mesh = new Mesh();
        mesh.SetVertices(points);
        mesh.SetUVs(0, points.Select(p => Vector2.zero).ToList());
        mesh.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
