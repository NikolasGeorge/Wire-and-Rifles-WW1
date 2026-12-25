using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The map's nature (the user: "make the nature look better"): the pack's dead trees, logs and
// rocks were two flat browns and stuck in the ground like poles. Here they get bark, stripped
// and scorched patches, moss, roots, splintered tops and twigs, round the pack's own shapes:
// same size, same solid parts, same names, so nothing on the map moves (Prefabs/Nature,
// variants of the pack's prefabs, which MapBuilder.LoadPrefab takes in their place). And
// what grows on the ground (NatureSetup.Ground.cs). No colours of the light are touched.
// Tools > Wire and Warfare > Set Up Nature; batch NatureSetup.RunFromCommandLine (Builds/nature).
public static partial class NatureSetup
{
    public const string Folder = "Assets/Prefabs/Nature";
    private const string Pack = "Assets/Stylized World War 1 - Western front/Prefabs/Environments/";
    private static readonly string[] Trees = Enumerable.Range(1, 10).Select(n => "Env_Tree_Dead_" + n.ToString("00")).ToArray();
    private static readonly string[] Lying = { "Env_Tree_Log_01", "Env_Tree_Shards_01", "Env_Tree_Shards_02" };
    private static readonly string[] Rocks = { "Env_Rock_01", "Env_Rock_02", "Env_Small_Rocks_01", "Env_Small_Rocks_02", "Env_Small_Rocks_03" };
    private const float Bark = 0f, Wood = 1f, Stone = 2f, Plain = 3f;

    private static readonly Color BarkBrown = new Color(0.315f, 0.283f, 0.24f), BarkWarm = new Color(0.345f, 0.282f, 0.215f), Charred = new Color(0.1f, 0.092f, 0.085f),
        BareWood = new Color(0.47f, 0.415f, 0.33f), RawWood = new Color(0.56f, 0.475f, 0.35f), Moss = new Color(0.215f, 0.225f, 0.115f), Earth = new Color(0.215f, 0.18f, 0.145f);

    // The pack's material for what wears ours, the canal's for the brook's; else the same one.
    public static Material AsBought(Material m)
    {
        string path = AssetDatabase.GetAssetPath(m);
        if (path == Folder + "/Nature.mat") return packs != null ? packs : packs = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + "Env_Tree_Dead_01.prefab").GetComponentInChildren<Renderer>().sharedMaterial;
        return path == "Assets/Data/Map/Brook Water.mat" ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Map/CanalWater.mat") : m;
    }

    private static Material packs;

    [MenuItem("Tools/Wire and Warfare/Set Up Nature")]
    public static void RunFromCommandLine()
    {
        var log = new StringBuilder("[Nature]\n");
        SetUp(log);
        Pictures();
        Debug.Log(log.ToString());
    }

    public static void SetUp(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Nature");
        PaintGrain();
        Material skin = Paint("Nature", 0.035f, 1f, false);

        foreach (string name in Trees.Concat(Lying).Concat(Rocks)) Dress(name, skin, log);
        MakeGround(log);
        AssetDatabase.SaveAssets();
    }

    // Once made it is the user's: tint, grain and wind on the .mat.
    private static Material Paint(string name, float sway, float grain, bool bothSides)
    {
        string path = Folder + "/" + name + ".mat";
        Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (paint == null)
        {
            paint = new Material(Shader.Find("Wire and Warfare/Nature")) { enableInstancing = true };
            paint.SetFloat("_Sway", sway);
            paint.SetFloat("_GrainDepth", grain);
            paint.SetFloat("_Cull", bothSides ? 0f : 2f);
            AssetDatabase.CreateAsset(paint, path);
        }

        paint.SetTexture("_Grain", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Grain.png"));
        EditorUtility.SetDirty(paint);
        return paint;
    }

    // ------------------------------------------------------------ the picture

    // Red = bark, green = wood, blue = stone, all in a few flat steps round 0.5; runs on at its edges.
    private static void PaintGrain()
    {
        const int wide = 256;
        string path = Folder + "/Grain.png";
        var dots = new Color[wide * wide];
        var dice = new System.Random(77);
        float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        var lattice = new float[64, 64];
        for (int i = 0; i < 64; i++) for (int k = 0; k < 64; k++) lattice[i, k] = Rnd(0f, 1f);

        // Noise that joins up with itself: across and down = how many cells to the picture.
        float Noise(float u, float v, int across, int down, int shift)
        {
            float x = u * across, y = v * down;
            int i = Mathf.FloorToInt(x), k = Mathf.FloorToInt(y);
            float fx = x - i, fy = y - k;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float At(int a, int b) => lattice[((a % across + across) % across + shift) % 64, ((b % down + down) % down + shift * 3) % 64];
            return Mathf.Lerp(Mathf.Lerp(At(i, k), At(i + 1, k), fx), Mathf.Lerp(At(i, k + 1), At(i + 1, k + 1), fx), fy);
        }

        (float at, float wide, float bend, int shift)[] cracks = Enumerable.Range(0, 9).Select(n => ((n + Rnd(0.1f, 0.9f)) / 9f, Rnd(0.012f, 0.026f), Rnd(0.02f, 0.05f), n * 5)).ToArray();
        (float at, float wide, float bend, int shift)[] lines = Enumerable.Range(0, 11).Select(n => ((n + Rnd(0f, 1f)) / 11f, Rnd(0.007f, 0.02f), Rnd(0.006f, 0.02f), n * 4 + 2)).ToArray();

        for (int y = 0; y < wide; y++)
        {
            for (int x = 0; x < wide; x++)
            {
                float u = (x + 0.5f) / wide, v = (y + 0.5f) / wide;

                // Plates of bark, each a shade of its own, dark cracks between, a light lip beside them.
                float bark = 0.5f + (Noise(u, v, 7, 3, 11) - 0.5f) * 0.3f;
                foreach (var c in cracks)
                {
                    float middle = c.at + (Noise(0f, v, 1, 6, c.shift) - 0.5f) * 2f * c.bend, off = Mathf.Repeat(u - middle + 0.5f, 1f) - 0.5f;
                    float open = c.wide * Mathf.Clamp01(Noise(0.5f, v, 1, 5, c.shift + 20) * 2.4f - 0.55f);
                    if (Mathf.Abs(off) < open) bark = 0.16f;
                    else if (off > 0f && off < open + 0.012f && open > 0.004f) bark = Mathf.Max(bark, 0.7f);
                }
                if (Noise(u, v, 9, 26, 31) > 0.86f) bark = Mathf.Min(bark, 0.3f);

                float wood = 0.5f + (Noise(u, v, 10, 2, 5) - 0.5f) * 0.26f;
                foreach (var c in lines)
                {
                    float middle = c.at + (Noise(0f, v, 1, 3, c.shift) - 0.5f) * 2f * c.bend, off = Mathf.Repeat(u - middle + 0.5f, 1f) - 0.5f;
                    if (Mathf.Abs(off) < c.wide * Mathf.Clamp01(Noise(0.2f, v, 1, 4, c.shift + 9) * 1.9f - 0.3f)) wood = 0.33f;
                }

                float stone = 0.5f + (Noise(u, v, 6, 6, 17) - 0.5f) * 0.45f + (Noise(u, v, 17, 17, 23) - 0.5f) * 0.2f;
                float Steps(float value, float step) => Mathf.Round(value / step) * step;
                dots[y * wide + x] = new Color(Mathf.Clamp01(Steps(bark, 0.06f)), Mathf.Clamp01(Steps(wood, 0.05f)), Mathf.Clamp01(Steps(stone, 0.08f)), 1f);
            }
        }

        var picture = new Texture2D(wide, wide, TextureFormat.RGB24, false, true);
        picture.SetPixels(dots);
        byte[] made = picture.EncodeToPNG();
        Object.DestroyImmediate(picture);
        if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(made)) return;
        File.WriteAllBytes(path, made);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 4;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------ building shapes

    private class Shape
    {
        public readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>(), uv = new List<Vector3>();
        public readonly List<Color32> paint = new List<Color32>();
        public readonly List<int> corners = new List<int>();
        public float tile = 0.36f;      // of the model's own metres to a picture (trees stand twice as large)

        // Flat, turned towards `towards`; the grain runs along `grain`.
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 towards, Color colour, float kind, Vector3 grain, float swayA = 0f, float swayB = 0f, float swayC = 0f, Vector3? lit = null)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) return;
            n.Normalize();
            if (Vector3.Dot(n, towards) < 0f) { (b, c, swayB, swayC) = (c, b, swayC, swayB); n = -n; }
            Vector3 up = Vector3.ProjectOnPlane(grain, n);
            up = up.sqrMagnitude < 1e-6f ? Vector3.ProjectOnPlane(Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right, n).normalized : up.normalized;
            Vector3 side = Vector3.Cross(n, up);
            float shift = Mathf.Repeat(Mathf.Sin(Mathf.Round(Vector3.Dot(n, new Vector3(12.9f, 78.2f, 37.7f)) * 40f)) * 437.5f, 1f);

            foreach ((Vector3 p, float sway) in new[] { (a, swayA), (b, swayB), (c, swayC) })
            {
                corners.Add(at.Count);
                at.Add(p);
                normal.Add(lit ?? n);
                uv.Add(new Vector3(Vector3.Dot(p, side) / tile + shift, Vector3.Dot(p, up) / tile + shift * 3f, kind));
                Color32 dot = colour;
                dot.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(sway) * 255f);
                paint.Add(dot);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 towards, Color colour, float kind, Vector3 grain, float swayAb = 0f, float swayCd = 0f, Vector3? lit = null)
        {
            Tri(a, b, c, towards, colour, kind, grain, swayAb, swayAb, swayCd, lit);
            Tri(a, c, d, towards, colour, kind, grain, swayAb, swayCd, swayCd, lit);
        }

        // Round along a path, pointed at its end; colour by how far along (0..1) and which way it looks.
        public void Tube(IList<Vector3> path, IList<float> thick, int sides, System.Func<float, Vector3, Color> colour, float kind, System.Func<float, float> sway = null)
        {
            Vector3 across = Vector3.zero;
            var before = new Vector3[sides];

            for (int i = 0; i < path.Count; i++)
            {
                Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                across = Vector3.ProjectOnPlane(i == 0 ? (Mathf.Abs(along.y) < 0.8f ? Vector3.up : Vector3.right) : across, along).normalized;
                Vector3 other = Vector3.Cross(along, across);
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++) { float a = (s + 0.5f * (i % 2)) / sides * Mathf.PI * 2f; ring[s] = path[i] + (across * Mathf.Cos(a) + other * Mathf.Sin(a)) * thick[i]; }

                for (int s = 0; s < sides && i > 0; s++)
                {
                    int t = (s + 1) % sides;
                    Vector3 middle = (path[i] + path[i - 1]) * 0.5f, away = (before[s] + before[t] + ring[s] + ring[t]) * 0.25f - middle;
                    float from = (i - 1f) / (path.Count - 1f), to = i / (path.Count - 1f);
                    Quad(before[s], before[t], ring[t], ring[s], away, colour((from + to) * 0.5f, away.normalized), kind, along, sway?.Invoke(from) ?? 0f, sway?.Invoke(to) ?? 0f);
                }

                before = ring;
            }
        }

        // A splinter: three-sided, from its foot to a point.
        public void Spike(Vector3 foot, Vector3 way, float tall, float wide, float turn, Color low, Color high)
        {
            Vector3 along = way.normalized, one = Vector3.ProjectOnPlane(Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right, along).normalized;
            var ring = new Vector3[3];
            for (int s = 0; s < 3; s++) ring[s] = foot + Quaternion.AngleAxis(turn + s * 120f, along) * one * (s == 0 ? wide * 0.55f : wide);
            Vector3 waist = foot + along * tall * 0.55f, tip = foot + along * tall;
            for (int s = 0; s < 3; s++)
            {
                Vector3 a = ring[s], b = ring[(s + 1) % 3], c = waist + (b - foot) * 0.6f, d = waist + (a - foot) * 0.6f, away = (a + b) * 0.5f - foot;
                Quad(a, b, c, d, away, low, Wood, along);
                Tri(d, c, tip, away, high, Wood, along);
            }
        }
    }

    // Written over in place, so that whatever uses it keeps it.
    private static Mesh Save(Shape shape, string name, string path)
    {
        Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == name);
        bool made = mesh == null;
        if (made) mesh = new Mesh { name = name }; else mesh.Clear();
        mesh.SetVertices(shape.at);
        mesh.SetNormals(shape.normal);
        mesh.SetColors(shape.paint);
        mesh.SetUVs(0, shape.uv);
        mesh.SetTriangles(shape.corners, 0);
        mesh.RecalculateBounds();

        if (made)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CreateAsset(mesh, path); else AssetDatabase.AddObjectToAsset(mesh, path);
        }

        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ------------------------------------------------------------ trees, logs and rocks

    private struct Face
    {
        public Vector3 a, b, c, normal, middle, grain;
        public float area;
        public Color seen;      // the pack's colour
        public bool cut;        // where it broke off
        public int[] welded;
    }

    private static float Cloudy(Vector3 p, float often, float shift)
    {
        p = p * often + new Vector3(31f + shift, 57f + shift * 1.7f, 83f + shift * 0.6f);
        return (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 11f, p.z) + Mathf.PerlinNoise(p.z + 23f, p.x)) / 3f;
    }

    private static float Dice(Vector3 p) => Mathf.Repeat(Mathf.Sin(Vector3.Dot(p, new Vector3(127.1f, 311.7f, 74.7f))) * 43758.547f, 1f);

    private static List<Face> FacesOf(Mesh mesh, Texture2D colours)
    {
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] t = mesh.triangles;
        var ids = new Dictionary<Vector3Int, int>();
        int Weld(Vector3 p) { var key = Vector3Int.RoundToInt(p * 2000f); if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count; return id; }
        var faces = new List<Face>();

        for (int i = 0; i < t.Length; i += 3)
        {
            var f = new Face { a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]] };
            Vector3 n = Vector3.Cross(f.b - f.a, f.c - f.a);
            f.area = n.magnitude * 0.5f;
            if (f.area < 1e-8f) continue;
            f.normal = n.normalized;
            f.middle = (f.a + f.b + f.c) / 3f;
            Vector2 at = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
            f.seen = colours.GetPixelBilinear(at.x, at.y);
            f.cut = f.seen.r > 0.335f;
            f.welded = new[] { Weld(f.a), Weld(f.b), Weld(f.c) };
            // Of a long strip's half the slanting edge is the longest, the second one runs along it.
            f.grain = new[] { f.b - f.a, f.c - f.b, f.a - f.c }.OrderBy(e => e.sqrMagnitude).ElementAt(1).normalized;
            faces.Add(f);
        }

        // Neighbours agree on which way the branch goes.
        for (int round = 0; round < 4; round++)
        {
            var round1 = new Vector3[ids.Count];
            foreach (Face f in faces) foreach (int id in f.welded) round1[id] += f.grain * (Vector3.Dot(f.grain, round1[id]) < 0f ? -f.area : f.area);
            for (int i = 0; i < faces.Count; i++)
            {
                Face f = faces[i];
                Vector3 sum = Vector3.zero;
                foreach (int id in f.welded) sum += round1[id].normalized * (Vector3.Dot(round1[id], f.grain) < 0f ? -1f : 1f);
                Vector3 flat = Vector3.ProjectOnPlane(f.grain + sum, f.normal);
                if (flat.sqrMagnitude > 1e-6f) f.grain = flat.normalized;
                faces[i] = f;
            }
        }

        return faces;
    }

    public static Texture2D Readable(Texture picture)
    {
        RenderTexture room = RenderTexture.GetTemporary(picture.width, picture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(picture, room);
        RenderTexture.active = room;
        var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(room);
        return copy;
    }

    private static void Dress(string name, Material skin, StringBuilder log)
    {
        GameObject bought = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + name + ".prefab");
        if (bought == null) { log.Append("  no ").Append(name).Append(" in the pack\n"); return; }

        var tree = (GameObject)PrefabUtility.InstantiatePrefab(bought);
        bool stands = Trees.Contains(name), rock = Rocks.Contains(name);
        int seed = System.Array.IndexOf(Trees.Concat(Lying).Concat(Rocks).ToArray(), name);
        string path = Folder + "/" + name + ".asset";
        log.Append("  ").Append(name).Append(':');
        Texture2D colours = null;

        foreach (MeshFilter part in tree.GetComponentsInChildren<MeshFilter>())
        {
            Renderer drawn = part.GetComponent<Renderer>();
            if (drawn.sharedMaterial == null || part.sharedMesh == null) continue;
            if (colours == null) colours = Readable(drawn.sharedMaterial.mainTexture);
            int level = part.name.EndsWith("_LOD1") ? 1 : part.name.EndsWith("_LOD2") ? 2 : part.name.EndsWith("_LOD3") ? 3 : 0;
            List<Face> faces = FacesOf(part.sharedMesh, colours);
            var shape = new Shape { tile = rock ? 0.8f : 0.36f };
            if (rock) PaintRock(shape, faces, seed); else PaintTree(shape, faces, seed, stands);
            if (!rock && level < 3) Broken(shape, faces, seed, level);
            if (stands && level < 2) Roots(shape, faces, seed, level);
            if (stands && level == 0) Twigs(shape, faces, seed);
            part.sharedMesh = Save(shape, part.name, path);
            var skins = drawn.sharedMaterials;
            for (int i = 0; i < skins.Length; i++) skins[i] = skin;
            drawn.sharedMaterials = skins;
            log.Append(' ').Append(faces.Count).Append('>').Append(shape.corners.Count / 3);
        }

        if (colours != null) Object.DestroyImmediate(colours);
        PrefabUtility.SaveAsPrefabAsset(tree, Folder + "/" + name + ".prefab");
        Object.DestroyImmediate(tree);
        log.Append('\n');
    }

    // Bark, warmer here and cooler there; stripped to the wood in patches, burnt down one side, moss and earth at its foot.
    private static (Color colour, float kind) Bark1(Vector3 p, Vector3 n, float high, int seed, bool stands)
    {
        float own = 0.88f + 0.24f * Dice(p + n);
        Color bark = Color.Lerp(BarkBrown, BarkWarm, Mathf.SmoothStep(0f, 1f, Cloudy(p, 2.1f, seed) * 2.4f - 0.7f));
        float kind = Bark;
        float up = high > 0.01f ? Mathf.Clamp01(p.y / high) : 0f;

        if (Cloudy(p, stands ? 2.6f : 3.4f, seed + 40f) + up * 0.05f > 0.6f && (!stands || p.y > 0.3f))
        {
            bark = BareWood * Mathf.Lerp(0.82f, 1.05f, Cloudy(p, 5f, seed));
            kind = Wood;
        }

        // Two trees in three were burnt; all of the stumps.
        if (seed % 3 != 1 || !stands)
        {
            Vector3 burnt = Quaternion.Euler(0f, seed * 137f, 0f) * Vector3.forward;
            float black = Vector3.Dot(new Vector3(n.x, 0f, n.z), burnt) * 0.42f + Cloudy(p, 1.7f, seed + 90f) * 1.5f - 0.62f + up * 0.12f;
            bark = Color.Lerp(bark, Charred, Mathf.SmoothStep(0f, 1f, black * 2.2f) * 0.9f);
        }

        float green = stands ? Mathf.Clamp01(1f - p.y / (0.34f + 0.4f * Cloudy(p, 2.3f, seed + 7f))) * (0.45f + 0.55f * Mathf.Clamp01(n.z)) : Mathf.Clamp01(n.y * 1.5f - 0.45f) * Mathf.Clamp01(Cloudy(p, 3f, seed + 7f) * 3f - 1.1f);
        bark = Color.Lerp(bark, Moss, green * 0.7f);
        if (green > 0.6f) kind = Stone;
        if (stands) bark = Color.Lerp(Earth, bark, Mathf.Clamp01(0.35f + p.y / 0.16f));
        return (bark * own, kind);
    }

    private static void PaintTree(Shape shape, List<Face> faces, int seed, bool stands)
    {
        float high = faces.Max(f => f.middle.y);

        foreach (Face f in faces)
        {
            if (f.cut)
            {
                Color raw = Color.Lerp(RawWood, BareWood, Dice(f.middle)) * (0.85f + 0.2f * Dice(f.middle + Vector3.one));
                shape.Tri(f.a, f.b, f.c, f.normal, raw, Wood, f.grain);
                continue;
            }

            (Color colour, float kind) = Bark1(f.middle, f.normal, high, seed, stands);
            shape.Tri(f.a, f.b, f.c, f.normal, colour, kind, f.grain);
        }
    }

    private static void PaintRock(Shape shape, List<Face> faces, int seed)
    {
        float low = faces.Min(f => f.middle.y), high = faces.Max(f => f.middle.y);

        foreach (Face f in faces)
        {
            Color stone = f.seen * (0.86f + 0.26f * Dice(f.middle)) * Mathf.Lerp(0.72f, 1.04f, Mathf.InverseLerp(low, Mathf.Lerp(low, high, 0.45f), f.middle.y));
            stone = Color.Lerp(stone, Moss * 1.1f, Mathf.Clamp01(f.normal.y * 1.6f - 0.6f) * Mathf.Clamp01(Cloudy(f.middle, 1.6f, seed) * 3.2f - 1.15f) * 0.75f);
            stone.a = 1f;
            shape.Tri(f.a, f.b, f.c, f.normal, stone, Stone, Vector3.up);
        }
    }

    // Splinters round every place where it broke off.
    private static void Broken(Shape shape, List<Face> faces, int seed, int level)
    {
        var left = faces.Where(f => f.cut).ToList();
        var dice = new System.Random(500 + seed);
        float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);

        while (left.Count > 0)
        {
            var group = new List<Face> { left[0] };
            left.RemoveAt(0);
            for (int i = 0; i < group.Count; i++)
                for (int k = left.Count - 1; k >= 0; k--)
                    if (left[k].welded.Intersect(group[i].welded).Any()) { group.Add(left[k]); left.RemoveAt(k); }

            Vector3 middle = Vector3.zero, way = Vector3.zero;
            float area = 0f;
            foreach (Face f in group) { middle += f.middle * f.area; way += f.normal * f.area; area += f.area; }
            if (area < 0.0006f || way.sqrMagnitude < 1e-10f) continue;
            middle /= area;
            way.Normalize();
            float wide = Mathf.Sqrt(area / Mathf.PI);
            int count = Mathf.Clamp(Mathf.RoundToInt(wide * 60f), 4, 10);
            if (level > 0) count = level == 1 ? Mathf.Max(3, count / 2) : 3;
            Vector3 one = Vector3.ProjectOnPlane(Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right, way).normalized;

            for (int i = 0; i < count; i++)
            {
                Vector3 out1 = Quaternion.AngleAxis((i + Rnd(-0.3f, 0.3f)) * 360f / count, way) * one;
                float tall = Mathf.Min(0.36f, wide * Rnd(0.35f, 1f) * Rnd(0.8f, dice.Next(4) == 0 ? 3.6f : 1.7f));
                Color low = Color.Lerp(RawWood, BareWood, Rnd(0f, 1f)) * Rnd(0.85f, 1.05f);
                shape.Spike(middle + out1 * wide * Rnd(0.45f, 0.85f) - way * wide * 0.12f, way + out1 * Rnd(-0.1f, 0.35f) + Vector3.up * 0.2f, tall, wide * Rnd(0.2f, 0.42f), Rnd(0f, 120f), low,
                    Color.Lerp(low, Charred, seed % 3 != 1 ? Rnd(0.3f, 0.95f) : Rnd(0f, 0.35f)));
            }
        }
    }

    // Out of the trunk and into the ground.
    private static void Roots(Shape shape, List<Face> faces, int seed, int level)
    {
        Vector3 foot = Vector3.zero;
        float weight = 0f;
        foreach (Face f in faces.Where(f => f.middle.y < 0.25f)) { foot += f.middle * f.area; weight += f.area; }
        if (weight <= 0f) return;
        foot /= weight;
        var dice = new System.Random(900 + seed);
        float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        int count = 5 + seed % 3;

        for (int i = 0; i < count; i++)
        {
            // Broad where it leaves the trunk, soon under the ground.
            float turn = (i + Rnd(-0.3f, 0.3f)) / count * Mathf.PI * 2f, reach = Rnd(0.16f, 0.4f), thick = Rnd(0.075f, 0.11f), high = Rnd(0.24f, 0.42f), bend = Rnd(-0.1f, 0.1f);
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), aside = new Vector3(-way.z, 0f, way.x);
            float trunk = faces.Where(f => f.middle.y < 0.3f).Select(f => Vector3.Dot(f.middle - foot, way)).DefaultIfEmpty(0.18f).Max();
            Vector3 At(float far, float y, float side) { Vector3 p = foot + way * far + aside * side; p.y = y; return p; }
            var path = new[] { At(trunk * 0.72f, high, 0f), At(trunk * 0.9f, high * 0.36f, 0f), At(trunk + reach * 0.3f, 0.01f, bend * 0.3f), At(trunk + reach * 0.7f, -0.025f, bend * 0.8f), At(trunk + reach, -0.07f, bend * 1.3f) };
            var width = new[] { thick * 0.45f, thick * 0.95f, thick * 0.8f, thick * 0.5f, thick * 0.18f };
            int own = i;
            shape.Tube(path, width, level == 0 ? 6 : 4, (t, n) => Color.Lerp(Bark1(new Vector3(own * 0.4f, 0.35f - t * 0.3f, t), n, 1f, seed, true).colour, Earth, t * 0.6f), Bark);
        }
    }

    // Thin twigs, mostly out at the ends of its branches; the wind has those.
    private static void Twigs(Shape shape, List<Face> faces, int seed)
    {
        float high = faces.Max(f => f.middle.y);
        if (high < 1f) return;
        var dice = new System.Random(1300 + seed);
        float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);

        foreach (Face f in Perches(faces, 7 + seed % 4, 1300 + seed))
        {
            Vector3 way = (f.normal + Vector3.up * Rnd(0.2f, 0.9f) + new Vector3(Rnd(-0.4f, 0.4f), 0f, Rnd(-0.4f, 0.4f))).normalized, aside = Vector3.Cross(way, Vector3.up).normalized;
            Color colour = Bark1(f.middle, f.normal, high, seed, true).colour * 0.85f;
            colour.a = 1f;
            Twig(shape, f.middle - f.normal * 0.02f, way, aside, Rnd(0.22f, 0.62f), Rnd(0.013f, 0.02f), colour, dice, 2);
        }
    }

    // Crooked, forking; tells where it ends.
    private static List<Vector3> Twig(Shape shape, Vector3 foot, Vector3 way, Vector3 aside, float length, float thick, Color colour, System.Random dice, int forks, float swayFrom = 0f)
    {
        float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        var ends = new List<Vector3>();
        var path = new List<Vector3> { foot };
        var width = new List<float> { thick };
        Vector3 going = way;
        const int joints = 4;

        for (int j = 1; j <= joints; j++)
        {
            path.Add(path[j - 1] + going * length / joints);
            width.Add(thick * Mathf.Lerp(1f, 0.18f, j / (float)joints));
            going = (going + aside * Rnd(-0.55f, 0.55f) + Vector3.up * Rnd(-0.25f, 0.45f)).normalized;
        }

        shape.Tube(path, width, 3, (t, n) => colour, Bark, t => swayFrom + t * 0.35f);
        ends.Add(path[joints]);
        ends.Add(path[joints - 1]);

        for (int k = 0; k < forks; k++)
        {
            int j = 1 + (k + dice.Next(2)) % (joints - 1);
            Vector3 off = (way * 0.7f + aside * (k % 2 == 0 ? 0.8f : -0.8f) + Vector3.up * Rnd(-0.1f, 0.5f)).normalized;
            ends.AddRange(Twig(shape, path[j], off, Vector3.Cross(off, Vector3.up).normalized, length * Rnd(0.35f, 0.6f), width[j] * 0.7f, colour, dice, 0, swayFrom + 0.35f * j / joints));
        }

        return ends;
    }

    // Spots up in the tree to grow something from: the further out the likelier.
    private static List<Face> Perches(List<Face> faces, int count, int seed)
    {
        float high = faces.Max(f => f.middle.y);
        Face[] there = faces.Where(f => !f.cut && f.middle.y > high * 0.42f).ToArray();
        var dice = new System.Random(seed);
        var some = new List<Face>();
        float Weight(Face f) => f.area * (1f + 9f * new Vector2(f.middle.x, f.middle.z).magnitude) * (0.6f + f.middle.y / high);
        float all = there.Sum(Weight);

        for (int i = 0; i < count * 4 && some.Count < count && there.Length > 0; i++)
        {
            float at = (float)dice.NextDouble() * all;
            Face f = there.FirstOrDefault(x => (at -= Weight(x)) <= 0f);
            if (f.welded == null || some.Any(o => Vector3.Distance(o.middle, f.middle) < 0.12f)) continue;
            some.Add(f);
        }

        return some;
    }

    // ------------------------------------------------------------ pictures

    private static void Pictures()
    {
        Directory.CreateDirectory("Builds/nature");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.5f, 0.52f, 0.54f);
        RenderSettings.ambientEquatorColor = new Color(0.42f, 0.41f, 0.39f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.18f);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 150f, 0f);
        string[] names = Trees.Concat(Lying).ToArray();
        // Above the pack's, below ours; then the feet, then the tops.
        const int wide = 300, high = 600;
        Sheet("trees", names.Length, wide, high, 2, (row, i) => (AssetDatabase.LoadAssetAtPath<GameObject>((row == 0 ? Pack : Folder + "/") + names[i] + ".prefab"), size => size, 14f));
        Sheet("trees-near", 6, 640, 480, 2, (row, i) => (AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + Trees[new[] { 1, 3, 4, 6, 7, 9 }[i]] + ".prefab"),
            size => row == 0 ? new Bounds(new Vector3(size.center.x, 0.35f, size.center.z), Vector3.one * 0.95f) : new Bounds(new Vector3(size.center.x, size.max.y - 0.5f, size.center.z), Vector3.one * 1.15f), 14f));
        Sheet("rocks", Rocks.Length, 480, 360, 2, (row, i) => (AssetDatabase.LoadAssetAtPath<GameObject>((row == 0 ? Pack : Folder + "/") + Rocks[i] + ".prefab"), size => size, 14f));
        GroundPictures();
    }

    private static void Sheet(string name, int columns, int wide, int high, int rows, System.Func<int, int, (GameObject what, System.Func<Bounds, Bounds> look, float view)> cell)
    {
        var sheet = new Texture2D(wide * columns, high * rows, TextureFormat.RGB24, false);
        var lens = new GameObject("Lens").AddComponent<Camera>();
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = new Color(0.62f, 0.67f, 0.71f);
        var target = new RenderTexture(wide, high, 24) { antiAliasing = 8 };
        lens.targetTexture = target;

        for (int row = 0; row < rows; row++)
        {
            for (int i = 0; i < columns; i++)
            {
                (GameObject what, System.Func<Bounds, Bounds> look, float view) = cell(row, i);
                if (what == null) continue;
                GameObject it = Object.Instantiate(what);
                foreach (LODGroup levels in it.GetComponentsInChildren<LODGroup>()) levels.ForceLOD(0);
                Renderer[] parts = it.GetComponentsInChildren<Renderer>().Where(r => !r.name.Contains("_LOD") || r.name.EndsWith("_LOD0")).ToArray();
                Bounds size = parts[0].bounds;
                foreach (Renderer r in parts) size.Encapsulate(r.bounds);
                size = look(size);
                lens.fieldOfView = view;
                float far = Mathf.Max(size.size.y, Mathf.Max(size.size.x, size.size.z) * high / wide) * 0.56f / Mathf.Tan(view * 0.5f * Mathf.Deg2Rad);
                lens.farClipPlane = far * 4f;
                lens.nearClipPlane = 0.02f;
                lens.transform.position = size.center + new Vector3(0.25f, 0.24f, -1f).normalized * far;
                lens.transform.LookAt(size.center);
                lens.Render();
                lens.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, wide, high), i * wide, (rows - 1 - row) * high);
                RenderTexture.active = null;
                Object.DestroyImmediate(it);
            }
        }

        File.WriteAllBytes("Builds/nature/" + name + ".png", sheet.EncodeToPNG());
        Object.DestroyImmediate(lens.gameObject);
        Object.DestroyImmediate(sheet);
    }
}
