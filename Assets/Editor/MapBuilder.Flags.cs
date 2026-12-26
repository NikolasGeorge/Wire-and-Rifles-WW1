using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// A flag over every objective (ObjectiveFlag). Outside the map's root, like the garrison: one that stands is
// left where it is, so they may be moved by hand; delete one and it is put up anew. A and C beside the road
// behind the front trench, B on the edge of the bridge, in nobody's way. The prefab: Prefabs/Map/Objective_Flag
// (delete it and it is made again), the cloth: Data/Map/Flags (painted once, then the user's).
// Batch FlagsFromCommandLine: only these, with pictures flags-1..5.
public static partial class MapBuilder
{
    public const string FlagsRootName = "Objective Flags (generated)";
    private const string FlagPrefabPath = "Assets/Prefabs/Map/Objective_Flag.prefab", FlagCloth = "Assets/Data/Map/Flags/";

    public static void FlagsFromCommandLine()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        report = new System.Text.StringBuilder();

        // REMAKE=1: pole and prefab anew, and all three put where the search puts them.
        if (System.Environment.GetEnvironmentVariable("REMAKE") == "1")
        {
            GameObject old = GameObject.Find(FlagsRootName);
            if (old != null) Object.DestroyImmediate(old);
            foreach (string made in new[] { FlagPrefabPath, FlagCloth + "Flag Pole.asset", FlagCloth + "Flag Foot.asset", FlagCloth + "Flag Shoe.asset", FlagCloth + "Flag Pole.mat", FlagCloth + "Flag Pole.png" }) AssetDatabase.DeleteAsset(made);
        }

        PlaceFlags();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log(report.ToString());
        ShootFlags(Path.GetFullPath("Builds/map-shots"));
    }

    private static void PlaceFlags()
    {
        GameObject root = GameObject.Find(FlagsRootName);
        if (root == null) root = new GameObject(FlagsRootName);
        GameObject prefab = FlagPrefab();

        foreach (ObjectiveCaptureZone zone in Object.FindObjectsByType<ObjectiveCaptureZone>())
        {
            bool stands = false;
            foreach (ObjectiveFlag there in root.GetComponentsInChildren<ObjectiveFlag>(true)) stands |= there.zone == zone;
            if (stands) continue;

            Vector3 at = FlagSpot(zone, out string where);
            var flag = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            flag.name = "Flag " + zone.objectiveLetter;
            flag.transform.position = at;
            flag.GetComponent<ObjectiveFlag>().zone = zone;
            bool onStone = where.StartsWith("on ");
            flag.transform.Find("Foot").gameObject.SetActive(!onStone);
            flag.transform.Find("Shoe").gameObject.SetActive(onStone);
            report.AppendLine("Flag " + zone.objectiveLetter + ": " + at.ToString("0.00") + " " + where);
        }
    }

    private static Vector3 FlagSpot(ObjectiveCaptureZone zone, out string where)
    {
        Vector3 middle = zone.transform.position;
        Physics.SyncTransforms();

        // The bridge: on the stones along the edge of its deck, half way over, the same for both sides. Nothing
        // of it goes down into the canal (the user).
        if (Mathf.Abs(middle.z) < 20f)
        {
            float edge = 47.1f;
            for (float x = 46.8f; x < 48f; x += 0.02f)
            {
                if (!Physics.Raycast(new Vector3(x, 30f, 0f), Vector3.down, out RaycastHit top, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || top.collider is TerrainCollider) break;
                edge = x;
            }

            Physics.Raycast(new Vector3(edge - 0.16f, 30f, 0f), Vector3.down, out RaycastHit stone, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            where = "on " + (stone.collider != null ? stone.collider.name : "NOTHING");
            return stone.point;
        }

        // Beside the road behind the trench: the nearest free place with nothing within 0.8 m.
        float rear = Mathf.Sign(middle.z);
        var best = new Vector3(middle.x + 4.5f, middle.y, middle.z + rear * 7f);
        float nearest = float.MaxValue;

        for (float x = 3.8f; x <= 9f; x += 0.4f)
        {
            for (float z = 5f; z <= 10f; z += 0.4f)
            {
                var above = new Vector3(middle.x + x, 30f, middle.z + rear * z);
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit ground, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || !(ground.collider is TerrainCollider) || ground.normal.y < 0.94f
                    || Physics.CheckCapsule(ground.point + Vector3.up * 1.3f, ground.point + Vector3.up * 8f, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                float off = Mathf.Abs(x - 4.4f) + Mathf.Abs(z - 6.5f);
                if (off >= nearest) continue;
                nearest = off;
                best = ground.point;
            }
        }

        where = nearest < float.MaxValue ? "free" : "NO FREE PLACE FOUND";
        return best;
    }

    // ---------------------------------------------------------------- the prefab

    private static GameObject FlagPrefab()
    {
        var made = AssetDatabase.LoadAssetAtPath<GameObject>(FlagPrefabPath);
        if (made != null) return made;
        Directory.CreateDirectory("Assets/Prefabs/Map");
        Directory.CreateDirectory("Assets/Data/Map/Flags");
        AssetDatabase.Refresh();

        var root = new GameObject("Objective_Flag");
        FlagPole(root.transform);
        var buried = root.transform.Find("Foot").gameObject.AddComponent<CapsuleCollider>();
        buried.radius = 0.07f;
        buried.height = 5f;
        buried.center = new Vector3(0f, -2.4f, 0f);
        var flag = root.AddComponent<ObjectiveFlag>();
        flag.alliedCloth = FlagMaterial("Flag Allied", (x, y) => UnionFlag(x, y));
        flag.centralCloth = FlagMaterial("Flag Central", (x, y) => ImperialFlag(x, y));

        // A little thinner than what is seen.
        var solid = root.AddComponent<CapsuleCollider>();
        solid.radius = 0.055f;
        solid.height = 8.7f + Taller;
        solid.center = new Vector3(0f, solid.height * 0.5f + 0.02f, 0f);

        made = PrefabUtility.SaveAsPrefabAsset(root, FlagPrefabPath);
        Object.DestroyImmediate(root);
        return made;
    }

    private static readonly Color PoleWood = new Color(0.36f, 0.29f, 0.21f), PoleIron = new Color(0.16f, 0.16f, 0.17f), PoleBrass = new Color(0.55f, 0.42f, 0.18f), PoleRope = new Color(0.55f, 0.49f, 0.37f);

    // 11.8 m, higher than the trees, or it would not be seen from the village. Foot = 5 m of it in the ground, for
    // when that is dug away; Shoe = the iron it stands in where it cannot go down (the bridge). One or the other.
    private const float Taller = 2.6f;

    private static void FlagPole(Transform root)
    {
        var points = new System.Collections.Generic.List<Vector3>();
        var colours = new System.Collections.Generic.List<Color>();
        var faces = new System.Collections.Generic.List<int>();

        void Turned(Vector3 at, float lean, params (float y, float r, Color colour)[] rings)
        {
            const int Sides = 10;

            for (int k = 0; k + 1 < rings.Length; k++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    Vector3 On(float y, float r, int side)
                    {
                        float turn = side * Mathf.PI * 2f / Sides + y * 0.05f;
                        return at + new Vector3(Mathf.Cos(turn) * r + y * lean, y, Mathf.Sin(turn) * r);
                    }

                    // The grain: every face its own shade, streaks that run on up the pole.
                    float shade = 0.86f + 0.28f * Mathf.PerlinNoise(s * 3.7f + 0.3f, rings[k].y * 0.23f + 5f);
                    Color low = rings[k].colour * shade, high = rings[k + 1].colour * shade;
                    int first = points.Count;
                    points.AddRange(new[] { On(rings[k].y, rings[k].r, s), On(rings[k + 1].y, rings[k + 1].r, s), On(rings[k + 1].y, rings[k + 1].r, s + 1), On(rings[k].y, rings[k].r, s + 1) });
                    colours.AddRange(new[] { low, high, high, low });
                    faces.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
            }
        }

        (float, float, Color) Wood(float y) => (y, Mathf.Lerp(0.1f, 0.05f, Mathf.InverseLerp(-1f, 9f + Taller, y)), Color.Lerp(PoleWood, PoleWood * 0.55f, Mathf.Clamp01(1f - y / 0.7f)));
        var parts = new System.Collections.Generic.List<(string name, int from)> { ("Foot", 0) };
        Turned(Vector3.zero, 0f, Wood(-5f), Wood(-2.5f), Wood(-1f), Wood(0f));
        parts.Add(("Shoe", points.Count));
        Turned(Vector3.zero, 0f, (0f, 0.2f, PoleIron), (0.035f, 0.2f, PoleIron * 1.3f), (0.045f, 0.185f, PoleIron * 1.4f), (0.06f, 0.135f, PoleIron * 1.1f), (0.34f, 0.118f, PoleIron * 1.3f), (0.36f, 0.1f, PoleIron));
        for (int bolt = 0; bolt < 4; bolt++) Turned(Quaternion.Euler(0f, 45f + 90f * bolt, 0f) * new Vector3(0.165f, 0.035f, 0f), 0f, (0f, 0.022f, PoleIron * 0.8f), (0.022f, 0.022f, PoleIron * 1.6f), (0.03f, 0.012f, PoleIron * 1.6f), (0.031f, 0f, PoleIron * 1.6f));
        parts.Add(("Pole", points.Count));
        var pole = new System.Collections.Generic.List<(float, float, Color)>();
        for (float y = 0f; y <= 8.81f + Taller; y += 0.6f) pole.Add(Wood(y));
        pole.Add(Wood(8.8f + Taller));
        Turned(Vector3.zero, 0f, pole.ToArray());

        // Iron bands, the cap, the ball on it.
        foreach (float y in new[] { 0.55f, 2.2f, 8.55f + Taller })
        {
            float r = Mathf.Lerp(0.1f, 0.05f, Mathf.InverseLerp(-1f, 9f + Taller, y)) + 0.012f;
            Turned(Vector3.zero, 0f, (y - 0.05f, r - 0.012f, PoleIron), (y - 0.045f, r, PoleIron * 1.3f), (y + 0.045f, r, PoleIron * 1.3f), (y + 0.05f, r - 0.012f, PoleIron));
        }
        Turned(Vector3.up * Taller, 0f, (8.78f, 0.075f, PoleIron), (8.84f, 0.08f, PoleIron * 1.3f), (8.88f, 0.035f, PoleBrass * 0.8f), (8.92f, 0.03f, PoleBrass),
            (8.95f, 0.07f, PoleBrass), (9.0f, 0.098f, PoleBrass * 1.15f), (9.06f, 0.105f, PoleBrass * 1.3f), (9.12f, 0.09f, PoleBrass * 1.2f), (9.17f, 0.05f, PoleBrass * 1.1f), (9.19f, 0f, PoleBrass));

        // The line it goes up on, both ways, with the cleat it is made fast to.
        Turned(new Vector3(0.095f, 0f, 0.02f), -0.003f, (1.15f, 0.008f, PoleRope), (4f, 0.008f, PoleRope * 1.1f), (8.7f + Taller, 0.008f, PoleRope));
        Turned(new Vector3(0.09f, 0f, -0.045f), -0.002f, (1.15f, 0.008f, PoleRope), (4.5f, 0.008f, PoleRope * 1.1f), (8.7f + Taller, 0.008f, PoleRope));
        Turned(new Vector3(0.105f, 0f, -0.012f), 0f, (1.0f, 0.008f, PoleIron), (1.02f, 0.018f, PoleIron * 1.4f), (1.3f, 0.018f, PoleIron * 1.4f), (1.32f, 0.008f, PoleIron));
        for (int i = 0; i < 4; i++) Turned(new Vector3(0.105f, 1.08f + i * 0.03f, -0.012f), 0f, (0f, 0.022f, PoleRope * 0.9f), (0.012f, 0.03f, PoleRope * 1.1f), (0.024f, 0.022f, PoleRope * 0.9f));

        // The colours as a picture, one small patch a quad: the usual shader has no colours on corners.
        int quads = points.Count / 4, wide = 32, high = Mathf.CeilToInt(quads / (float)wide);
        var picture = new Texture2D(wide * 4, high * 4, TextureFormat.RGB24, false);
        var uv = new Vector2[points.Count];

        for (int q = 0; q < quads; q++)
        {
            int px = q % wide * 4, py = q / wide * 4;
            for (int i = 0; i < 16; i++) picture.SetPixel(px + i % 4, py + i / 4, Color.Lerp(colours[q * 4], colours[q * 4 + 1], (i / 4) / 3f) * (0.94f + 0.03f * (i % 4)));
            float u = (px + 0.6f) / picture.width, u2 = (px + 3.4f) / picture.width, v = (py + 0.6f) / picture.height, v2 = (py + 3.4f) / picture.height;
            uv[q * 4] = new Vector2(u, v); uv[q * 4 + 1] = new Vector2(u, v2); uv[q * 4 + 2] = new Vector2(u2, v2); uv[q * 4 + 3] = new Vector2(u2, v);
        }

        Material paint = FlagPaint("Flag Pole", picture, false);

        for (int part = 0; part < parts.Count; part++)
        {
            int from = parts[part].from, till = part + 1 < parts.Count ? parts[part + 1].from : points.Count;
            var mesh = new Mesh { name = "Flag " + parts[part].name };
            mesh.SetVertices(points.GetRange(from, till - from));
            mesh.uv = new System.ArraySegment<Vector2>(uv, from, till - from).ToArray();
            mesh.SetTriangles(faces.GetRange(from / 4 * 6, (till - from) / 4 * 6).ConvertAll(corner => corner - from), 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, FlagCloth + "Flag " + parts[part].name + ".asset");

            var seen = new GameObject(parts[part].name);
            seen.transform.SetParent(root, false);
            seen.AddComponent<MeshFilter>().sharedMesh = mesh;
            seen.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }
    }

    // ---------------------------------------------------------------- the cloth

    // x, y: 0 to 1 from the pole and from the lower edge.
    private static Material FlagMaterial(string name, System.Func<float, float, Color> pattern)
    {
        const int W = 640, H = 400;
        var picture = new Texture2D(W, H, TextureFormat.RGBA32, false);
        int seed = name.Contains("Allied") ? 11 : 47;

        for (int py = 0; py < H; py++)
        {
            for (int px = 0; px < W; px++)
            {
                float x = (px + 0.5f) / W, y = (py + 0.5f) / H;
                Color c = pattern(x, y);

                // Months in the open: faded unevenly, smoke and rain down it, the seams, the weave.
                float cloud = Mathf.PerlinNoise(x * 5f + seed, y * 3.4f), fine = Mathf.PerlinNoise(x * 23f, y * 17f + seed), runs = Mathf.PerlinNoise(x * 42f + seed, y * 1.6f);
                Color faded = Color.Lerp(c, new Color(0.62f, 0.57f, 0.48f), 0.08f + 0.12f * cloud);
                float dirt = Mathf.Clamp01((runs - 0.52f) * 1.5f) * 0.32f + Mathf.Clamp01((fine - 0.6f) * 1.6f) * 0.2f + Mathf.Clamp01(x - 0.8f) * 0.7f + Mathf.Clamp01(0.12f - y) * 1.4f;
                c = Color.Lerp(faded, new Color(0.17f, 0.14f, 0.11f), Mathf.Min(0.55f, dirt));
                float weave = 1f + 0.035f * (((px / 2 + py / 2) & 1) == 0 ? 1f : -1f);
                foreach (float seam in new[] { 1f / 3f, 2f / 3f }) if (Mathf.Abs(y - seam) < 0.004f) weave *= 0.82f;
                if (x < 0.035f) c = Color.Lerp(c, new Color(0.6f, 0.55f, 0.44f), 0.85f);        // the band along the pole
                if (Mathf.Abs(x - 0.035f) < 0.0025f || Mathf.Abs(y - 0.015f) < 0.003f || Mathf.Abs(y - 0.985f) < 0.003f) weave *= 0.78f;
                c *= weave;

                // Frayed where it cracks in the wind, and a few holes with scorched edges.
                float edge = 0.985f - 0.05f * Mathf.PerlinNoise(y * 14f, seed) - 0.055f * Mathf.Pow(Mathf.PerlinNoise(y * 46f, seed + 9f), 2f) - (y < 0.2f ? (0.2f - y) * 0.22f : 0f);
                bool there = x < edge;

                foreach (Vector3 hole in FlagHoles(seed))
                {
                    float off = new Vector2((x - hole.x) * W / H, y - hole.y).magnitude * (0.8f + 0.5f * Mathf.PerlinNoise(x * 60f, y * 60f + seed));
                    if (off < hole.z) there = false;
                    else if (off < hole.z * 1.7f) c = Color.Lerp(c * 0.45f, c, (off / hole.z - 1f) / 0.7f);
                }

                c.a = there ? 1f : 0f;
                picture.SetPixel(px, py, c);
            }
        }

        return FlagPaint(name, picture, true);
    }

    private static Vector3[] FlagHoles(int seed) => seed == 11
        ? new[] { new Vector3(0.7f, 0.28f, 0.021f), new Vector3(0.74f, 0.35f, 0.012f), new Vector3(0.42f, 0.83f, 0.013f), new Vector3(0.88f, 0.71f, 0.028f) }
        : new[] { new Vector3(0.66f, 0.74f, 0.019f), new Vector3(0.83f, 0.2f, 0.026f), new Vector3(0.79f, 0.27f, 0.011f), new Vector3(0.31f, 0.19f, 0.013f) };

    private static Material FlagPaint(string name, Texture2D picture, bool cut)
    {
        string path = FlagCloth + name;
        picture.Apply();

        if (!File.Exists(path + ".png"))
        {
            File.WriteAllBytes(path + ".png", picture.EncodeToPNG());
            AssetDatabase.ImportAsset(path + ".png");
            var import = (TextureImporter)AssetImporter.GetAtPath(path + ".png");
            import.mipmapEnabled = cut;
            import.alphaIsTransparency = cut;
            import.mipMapsPreserveCoverage = cut;
            import.alphaTestReferenceValue = 0.5f;
            import.anisoLevel = 4;
            import.wrapMode = TextureWrapMode.Clamp;
            import.SaveAndReimport();
        }

        Object.DestroyImmediate(picture);
        var paint = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
        if (paint != null) return paint;
        paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + ".png"));
        paint.SetFloat("_Smoothness", cut ? 0.05f : 0.22f);

        if (cut)
        {
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", 0.5f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }

        AssetDatabase.CreateAsset(paint, path + ".mat");
        return paint;
    }

    private static readonly Color FlagBlue = new Color(0.11f, 0.15f, 0.34f), FlagRed = new Color(0.58f, 0.1f, 0.11f), FlagWhite = new Color(0.84f, 0.8f, 0.71f), FlagBlack = new Color(0.085f, 0.082f, 0.085f);

    // The Union Flag, 60 x 30: the red of its diagonals is off their middle, the other way round in the outer half.
    private static Color UnionFlag(float x, float y)
    {
        float u = (x - 0.5f) * 60f, v = (y - 0.5f) * 30f;
        if (Mathf.Abs(u) < 3f || Mathf.Abs(v) < 3f) return FlagRed;
        if (Mathf.Abs(u) < 5f || Mathf.Abs(v) < 5f) return FlagWhite;

        foreach (float lean in new[] { 0.5f, -0.5f })
        {
            // Only the arm of it that is in this quarter.
            if (lean * u * v < 0f) continue;
            float over = (v - lean * u) / 1.118f;
            if (u < 0f ? over <= 0f && over > -2f : over >= 0f && over < 2f) return FlagRed;
            if (Mathf.Abs(over) < 3f) return FlagWhite;
        }

        return FlagBlue;
    }

    // Black, white and red, with the cross of the navy's jack: told from the other one from far off.
    private static Color ImperialFlag(float x, float y)
    {
        float u = (x - 0.44f) * 3.2f, v = (y - 0.5f) * 2f, long_ = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)), across = Mathf.Min(Mathf.Abs(u), Mathf.Abs(v));
        const float Arm = 0.5f;
        float half = 0.075f + 0.13f * Mathf.Pow(Mathf.Clamp01(long_ / Arm), 1.6f);
        if (long_ < Arm && across < half) return FlagBlack;
        if (long_ < Arm + 0.035f && across < half + 0.035f) return FlagWhite;
        return v > 1f / 3f ? FlagBlack : v > -1f / 3f ? FlagWhite : FlagRed;
    }

    // ---------------------------------------------------------------- pictures

    private static void ShootFlags(string folder)
    {
        Vector3 a = Vector3.zero, b = Vector3.zero, c = Vector3.zero;

        foreach (ObjectiveFlag flag in Object.FindObjectsByType<ObjectiveFlag>())
        {
            string letter = flag.zone.objectiveLetter;
            flag.Show(letter == "A" ? 100f : letter == "C" ? -100f : 62f, 2.3f);
            if (letter == "A") a = flag.transform.position; else if (letter == "C") c = flag.transform.position; else b = flag.transform.position;
        }

        void Look(string name, Vector3 from, Vector3 at) { for (int twice = 0; twice < 2; twice++) Shoot(folder, name, from, Quaternion.LookRotation(at - from), 0f); }

        Look("flags-1", a + new Vector3(2.2f, 4.6f, -5.6f), a + new Vector3(1.5f, 7f, 0f));
        Look("flags-2", c + new Vector3(2.2f, 4.6f, 5.6f), c + new Vector3(1.5f, 7f, 0f));
        Look("flags-3", b + new Vector3(9f, 1.6f, 15f), b + new Vector3(0f, 3f, 0f));
        Look("flags-6", b + new Vector3(-2.6f, 1.7f, -2.2f), b + new Vector3(0f, 0.7f, 0f));
        Look("flags-4", a + new Vector3(-7f, 1.9f, 12f), a + new Vector3(1f, 3.4f, 0f));
        Look("flags-5", new Vector3(47f, 2.7f, 60f), a + Vector3.up * 4f);
    }
}
