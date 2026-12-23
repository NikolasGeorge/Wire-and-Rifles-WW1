using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The timber of a trench, made from the WW1 pack's own pieces: its plank walls
// come with a block of earth behind them, which would lie on our ground like a
// slab, so only the planks and posts are taken, on both sides of one wall. The
// pack's fire step gets a lower tread in front. The wall that players build is two
// of the pack's sandbag walls between two such rows of boards. Made once into
// Assets/Prefabs/Trench and put on Resources/FortificationVisuals; delete a prefab
// there to have it made again. Batch: TrenchKitSetup.RunFromCommandLine.
public static class TrenchKitSetup
{
    public const string Folder = "Assets/Prefabs/Trench";
    public const string Built = "Trench_Wall_01";       // what players build: sandbags between two rows of boards
    public const string WallA = "Trench_Timber_01";     // even boards: only on the map
    public const string WallB = "Trench_Timber_02";     // boards of all widths: only on the map
    public static readonly string[] Old = { "Trench_Timber_Old_01", "Trench_Timber_Old_02", "Trench_Timber_Old_03" };     // the same, rotten: what players replace
    public const string Step = "Trench_Step_01";
    public const string Roof = "Trench_Roof_01";        // sheets of iron from one side to the other
    public const string EarthA = "Trench_Earth_01";     // thrown up behind a wall: only on the map
    public const string EarthB = "Trench_Earth_02";
    public const string EarthCorner = "Trench_Earth_Corner";    // round the outside of a bend

    private const string Pack = "Assets/Stylized World War 1 - Western front/Prefabs/Environments/";
    private const string Wood = "World_War_1_01";

    // As long and as tall as the sandbag wall it takes the place of.
    private const float WallLength = 3.05f;
    private const float WallHeight = 2.2f;

    // Tall enough to fire over a wall from, standing; as long as a wall is from
    // post to post.
    public const float StepHeight = 0.72f;
    private const float StepLength = 2.85f;
    private const float TreadShare = 0.5f;

    [MenuItem("Tools/Wire and Warfare/Set Up Trench Kit", priority = 36)]
    public static void RunFromMenu() => SetUp();

    public static void RunFromCommandLine() => SetUp();

    public static void SetUp()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Trench");

        GameObject wall = Make(Built, FilledWall);
        Make(WallA, () => Wall("Env_Trench_01_01"));
        Make(WallB, () => Wall("Env_Trench_01_08"));
        var old = new GameObject[Old.Length];
        for (int i = 0; i < Old.Length; i++) old[i] = Make(Old[i], () => Wall("Env_Trench_01_08", OldHeight), i + 1);     // its boards are pieces of their own
        foreach (string boards in Old.Concat(new[] { WallA, WallB })) MarkAsBoards(boards);
        GameObject step = Make(Step, FireStep);
        GameObject roof = MakeRoof();
        Material iron = RoofIron();
        MakeEarth(EarthA, 11);
        MakeEarth(EarthB, 23);
        MakeEarth(EarthCorner, 0);
        FortificationVisuals visuals = AssetDatabase.LoadAssetAtPath<FortificationVisuals>("Assets/Resources/FortificationVisuals.asset");

        if (visuals.trenchWall != wall || visuals.fireStep != step || visuals.corrugatedRoof != roof || visuals.roofIron != iron || !visuals.oldTrenchWalls.SequenceEqual(old))
        {
            visuals.oldTrenchWalls = old;
            visuals.trenchWall = wall;
            visuals.fireStep = step;
            visuals.corrugatedRoof = roof;
            visuals.roofIron = iron;
            EditorUtility.SetDirty(visuals);
            AssetDatabase.SaveAssets();
        }

        FortificationVisuals.HalfWall[] halves = System.Enum.GetValues(typeof(FortificationManager.HalfLook)).Cast<FortificationManager.HalfLook>()
            .Select(look => new FortificationVisuals.HalfWall { left = MakeSandbagHalf(-1, look), right = MakeSandbagHalf(1, look) }).ToArray();
        GameObject sandbags = MakeSandbags(halves[(int)FortificationManager.HalfLook.Joined]);

        if (visuals.sandbags != sandbags || !visuals.sandbagHalves.Select(h => (h.left, h.right)).SequenceEqual(halves.Select(h => (h.left, h.right))))
        {
            visuals.sandbags = sandbags;
            visuals.sandbagHalves = halves;
            EditorUtility.SetDirty(visuals);
        }

        for (int i = 0; i < visuals.sandbagHalves.Length; i++)
        {
            FortificationVisuals.HalfWall half = visuals.sandbagHalves[i];
            Bounds[] left = SolidOf(FortificationType.Sandbags, -1, (FortificationManager.HalfLook)i), right = SolidOf(FortificationType.Sandbags, 1, (FortificationManager.HalfLook)i);
            if (Same(half.leftSolid, left) && Same(half.rightSolid, right)) continue;
            half.leftSolid = left;
            half.rightSolid = right;
            EditorUtility.SetDirty(visuals);
        }

        AssetDatabase.SaveAssets();
        Bounds[] wallSolid = SolidOf(FortificationType.TrenchWall);

        if (!Same(visuals.trenchWallSolid, wallSolid))
        {
            visuals.trenchWallSolid = wallSolid;
            EditorUtility.SetDirty(visuals);
            AssetDatabase.SaveAssets();
        }

        MakeDressing();
    }

    // ---- What is solid of a wall ----

    private static bool Same(Bounds[] one, Bounds[] other)
    {
        return one != null && one.Length == other.Length
            && one.Zip(other, (a, b) => (a.center - b.center).magnitude + (a.size - b.size).magnitude < 0.001f).All(same => same);
    }

    // Boxes one on top of the other, each as wide as the model is there: the finest
    // model cut through every few centimetres, cuts that are alike put together. Where
    // it gets narrower they are a little smaller than what is seen (the user's rule: a
    // shot must never be stopped by nothing); at full width they meet the next piece.
    private static Bounds[] SolidOf(FortificationType type, int half = 0, FortificationManager.HalfLook look = FortificationManager.HalfLook.Alone)
    {
        const float smaller = 0.03f;
        float step = half != 0 ? 0.03f : 0.025f, alike = half != 0 ? 0.045f : 0.025f;
        GameObject piece = FortificationManager.BuildVisual(type, Vector3.zero, Quaternion.identity, new Vector2(half, 0f));
        var corners = new List<Vector3>();
        bool joined = look == FortificationManager.HalfLook.Joined;
        if (half != 0) FortificationManager.ShowHalf(piece, look);

        try
        {
            LODGroup group = piece.GetComponentInChildren<LODGroup>();
            IEnumerable<MeshFilter> parts = group != null ? group.GetLODs()[0].renderers.Select(r => r.GetComponent<MeshFilter>()) : piece.GetComponentsInChildren<MeshFilter>();

            foreach (MeshFilter part in parts)
            {
                Vector3[] all = part.sharedMesh.vertices;
                corners.AddRange(part.sharedMesh.triangles.Select(i => part.transform.localToWorldMatrix.MultiplyPoint3x4(all[i])));
            }
        }
        finally
        {
            Object.DestroyImmediate(piece);
        }

        float bottom = corners.Min(c => c.y), top = corners.Max(c => c.y);
        int cuts = Mathf.CeilToInt((top - bottom) / step);
        float tall = (top - bottom) / cuts;
        var solid = new List<Bounds>();
        Bounds last = default;

        for (int n = 0; n < cuts; n++)
        {
            float y = bottom + (n + 0.5f) * tall;
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;

            for (int i = 0; i < corners.Count; i++)
            {
                Vector3 a = corners[i], b = corners[i % 3 == 2 ? i - 2 : i + 1];

                if (a.y > y != b.y > y)
                {
                    Vector3 at = Vector3.Lerp(a, b, (y - a.y) / (b.y - a.y));
                    low = Vector3.Min(low, at);
                    high = Vector3.Max(high, at);
                }
            }

            // Nothing there: as wide as below.
            if (low.x > high.x)
            {
                low = last.min;
                high = last.max;
            }

            low.y = bottom + n * tall;
            high.y = low.y + tall;
            var cut = new Bounds();
            cut.SetMinMax(low, high);

            if (n > 0 && Mathf.Abs(low.x - last.min.x) < alike && Mathf.Abs(high.x - last.max.x) < alike && Mathf.Abs(low.z - last.min.z) < alike && Mathf.Abs(high.z - last.max.z) < alike)
            {
                last.Encapsulate(cut);
                solid[solid.Count - 1] = last;
            }
            else
            {
                last = cut;
                solid.Add(cut);
            }
        }

        float widest = solid.Max(part => part.size.x);

        for (int i = 0; i < solid.Count; i++)
        {
            Bounds part = solid[i];

            if (half != 0)
            {
                // Its ends, both faces and the top; where it meets the other half it is as
                // long as it is seen.
                Vector3 low = part.min, high = part.max;
                if (half < 0 || !joined) low.x += smaller;
                if (half > 0 || !joined) high.x -= smaller;
                low.z += 0.02f;
                high.z -= 0.02f;
                if (i == solid.Count - 1) high.y = Mathf.Max(low.y + 0.01f, high.y - 0.02f);
                part.SetMinMax(low, high);
                solid[i] = part;
            }
            else if (part.size.x < widest - 0.05f)
            {
                part.size = new Vector3(part.size.x - 2f * smaller, part.size.y, part.size.z);
                solid[i] = part;
            }
        }

        foreach (Bounds part in solid) Debug.Log("[TrenchKit] solid " + type + ": " + part.min.ToString("0.00") + " to " + part.max.ToString("0.00"));
        return solid.ToArray();
    }

    // ---- Sandbags: two halves ----

    private const float BagsLong = FortificationManager.HalfStep * 4f, BagsTall = 0.95f, BagsDeep = 0.5f;     // as the pack's own wall, which is all of one piece
    private const int BagRows = 6;
    private const float Bare = 0.3f;     // of a row: the middle of its bags, which reach into the one below

    // Stacked of the pack's single bags. Joined: the rows of the two halves fit into each
    // other in the middle. By itself: an L, its upper rows a bag shorter, tidy at both ends
    // (the user's wish: half a wall must look good alone). Carrying more: straight up at
    // both ends. The foot of its own middle is the pivot.
    private static GameObject MakeSandbagHalf(int side, FortificationManager.HalfLook look)
    {
        bool joined = look == FortificationManager.HalfLook.Joined;
        string name = "Sandbag_Wall_Half_" + (side < 0 ? "Left" : "Right") + (look == FortificationManager.HalfLook.Alone ? "" : "_" + look), path = Folder + "/" + name + ".prefab", meshes = Folder + "/" + name + ".asset";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;

        var bags = new[] { "01", "02" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stylized World War 1 - Western front/Prefabs/Props/Prop_Sandbag_Singles_" + n + ".prefab")).ToArray();
        LOD[][] levels = bags.Select(bag => bag.GetComponentInChildren<LODGroup>().GetLODs()).ToArray();
        var lain = new List<(int bag, Matrix4x4 at)>();
        var core = new List<Bounds>();
        var random = new System.Random(1914 + side);
        float Off(float most) => ((float)random.NextDouble() * 2f - 1f) * most;
        const float full = BagsLong / 5f, end = BagsLong * 0.5f;
        float row = BagsTall / BagRows;

        for (int r = 0; r < BagRows; r++)
        {
            // Every other row begins with a bag laid across. Where it meets the other half
            // the rows end half a bag further out or in, by turns.
            var spots = new List<(float x, bool across)>();
            float cut = r % 2 != 0 ? 0f : r % 4 == 0 ? full * 0.5f : -full * 0.5f;

            if (!joined)
            {
                // From its high end to the middle of the whole, or a bag less: as many as go
                // in, one across before them or after them by turns.
                bool foot = r < BagRows / 2 || look == FortificationManager.HalfLook.Carrying;
                float at = -end;
                cut = foot ? 0f : full * side;
                if (r % 2 != 0) { spots.Add((at + full * 0.25f, true)); at += full * 0.5f; }
                for (int i = foot ? 2 : 1; i > 0; i--) { spots.Add((at + full * 0.5f, false)); at += full; }
                if (r % 2 == 0) spots.Add((at + full * 0.25f, true));
                if (side > 0) spots = spots.Select(s => (-s.x, s.across)).ToList();
            }
            else if (r % 2 == 0) for (int i = 0; i < 5; i++) spots.Add((-end + full * (i + 0.5f), false));
            else
            {
                spots.Add((-end + full * 0.25f, true));
                for (int i = 0; i < 4; i++) spots.Add((-end + full * (i + 1f), false));
                spots.Add((end - full * 0.25f, true));
            }

            // Something dark behind the bags, or one sees through between them: well inside,
            // where only the gaps show it, and thin at the round ends of a row. Where no other
            // row lies on it, below the lowest of its bags (the user's wish: it showed between
            // them). From where on, seen from the high end: all of the top row, the foot of an L.
            float low = r * row + (r == 0 ? 0.01f : -0.06f), high = (r + 1) * row - 0.05f, bare = r * row + Bare * row;
            float bareFrom = r == BagRows - 1 ? 0f : look == FortificationManager.HalfLook.Alone && r == BagRows / 2 - 1 ? end - full - 0.12f : float.MaxValue;

            foreach ((float from, float to, float deep) in new[] { (-end + 0.08f, cut - 0.1f, 0.12f), (cut - 0.1f, cut - 0.02f, 0.05f), (cut + 0.02f, cut + 0.1f, 0.05f), (cut + 0.1f, end - 0.08f, 0.12f) })
            {
                if (from + to < cut * 2f != side < 0) continue;
                var part = new Bounds();
                float less = deep < 0.1f ? 0.05f : 0f;
                float near = side < 0 ? from + end : end - to, far = side < 0 ? to + end : end - from;

                foreach ((float a, float b, float up) in new[] { (near, Mathf.Min(far, bareFrom), high - less), (Mathf.Max(near, bareFrom), far, Mathf.Min(high - less, bare)) })
                {
                    if (b - a < 0.01f) continue;
                    part.SetMinMax(new Vector3((side < 0 ? a - end : end - b) - side * end * 0.5f, low + less * 0.5f, -deep), new Vector3((side < 0 ? b - end : end - a) - side * end * 0.5f, up, deep));
                    core.Add(part);
                }
            }

            foreach ((float x, bool across) in spots)
            {
                int kind = random.Next(2);
                float turn = (across ? 90f : 0f) + (random.Next(2) == 0 ? 180f : 0f) + Off(2.5f);
                var jolt = new Vector3(Off(0.006f), Off(0.005f), Off(0.012f));
                if (x < cut != side < 0) continue;

                // As long as its place and a little more, as high as its row and pressed into the next.
                Bounds size = FortificationManager.SizeOf(bags[kind].transform);
                Vector3 to = across ? new Vector3(BagsDeep * 0.97f, row * 1.4f, full * 0.5f * 1.08f) : new Vector3(full * 1.1f, row * 1.4f, BagsDeep * 0.97f);
                var scale = new Vector3(to.x / size.size.x, to.y / size.size.y, to.z / size.size.z);
                lain.Add((kind, Matrix4x4.TRS(new Vector3(x - side * end * 0.5f, r * row - (r == 0 ? 0f : row * 0.4f), 0f) + jolt, Quaternion.Euler(0f, turn, Off(1f)), scale)
                    * Matrix4x4.Translate(new Vector3(-size.center.x, -size.min.y, -size.center.z)) * Matrix4x4.Scale(bags[kind].transform.localScale) * bags[kind].transform.worldToLocalMatrix));
            }
        }

        var root = new GameObject(name);
        LODGroup group = root.AddComponent<LODGroup>();
        int count = levels.Min(l => l.Length);
        float[] until = { 0.5f, 0.3f, 0.15f, 0.012f };     // two of them take the place of one wall: coarser sooner
        var lods = new LOD[count];
        // From further off one box does.
        var plain = new Bounds();
        plain.SetMinMax(new Vector3(core.Where(c => c.extents.z > 0.1f).Max(c => side < 0 ? float.MinValue : c.min.x), 0.01f, -0.13f), new Vector3(core.Max(c => c.max.x) - 0.05f, BagsTall - (1f - Bare) * row, 0.13f));
        if (side < 0) plain.SetMinMax(new Vector3(core.Min(c => c.min.x) + 0.05f, plain.min.y, plain.min.z), new Vector3(core.Where(c => c.extents.z > 0.1f).Min(c => c.max.x), plain.max.y, plain.max.z));
        string counts = "";
        AssetDatabase.DeleteAsset(meshes);

        for (int i = 0; i < count; i++)
        {
            var parts = lain.Select(l =>
            {
                Renderer seen = levels[l.bag][i].renderers[0];
                return new CombineInstance { mesh = seen.GetComponent<MeshFilter>().sharedMesh, transform = l.at * seen.transform.localToWorldMatrix };
            }).Append(new CombineInstance { mesh = Core(i < 2 ? core : new List<Bounds> { plain }, levels[0][0].renderers[0].GetComponent<MeshFilter>().sharedMesh.uv[0]), transform = Matrix4x4.identity }).ToArray();
            var mesh = new Mesh { name = name + "_LOD" + i };
            mesh.CombineMeshes(parts, true, true);
            mesh.RecalculateBounds();
            if (i == 0) AssetDatabase.CreateAsset(mesh, meshes); else AssetDatabase.AddObjectToAsset(mesh, meshes);
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = levels[0][0].renderers[0].sharedMaterials;
            lods[i] = new LOD(i == count - 1 ? until[until.Length - 1] : until[i], new Renderer[] { part.GetComponent<MeshRenderer>() });
            counts += (i > 0 ? " / " : "") + mesh.triangles.Length / 3;
        }

        group.SetLODs(lods);
        group.RecalculateBounds();
        AssetDatabase.SaveAssets();
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[TrenchKit] Made " + name + ": " + lain.Count + " bags, " + counts + " triangles, " + FortificationManager.SizeOf(made.transform).min.ToString("0.00") + " to " + FortificationManager.SizeOf(made.transform).max.ToString("0.00"));
        return made;
    }

    // Plain boxes, all of the one colour the palette has at that spot.
    public static Mesh Core(List<Bounds> boxes, Vector2 colour)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var corners = new List<int>();

        foreach (Bounds box in boxes)
        {
            foreach (Vector3 way in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 one = new Vector3(way.y, way.z, way.x), other = Vector3.Cross(way, one);
                int first = points.Count;

                foreach ((float a, float b) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    points.Add(box.center + Vector3.Scale(box.extents, way + one * a + other * b));
                    normals.Add(way);
                }

                corners.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }

        // Seen from outside.
        for (int i = 0; i < corners.Count; i += 3)
        {
            Vector3 a = points[corners[i]];
            if (Vector3.Dot(Vector3.Cross(points[corners[i + 1]] - a, points[corners[i + 2]] - a), normals[corners[i]]) < 0f) (corners[i + 1], corners[i + 2]) = (corners[i + 2], corners[i + 1]);
        }

        var mesh = new Mesh();
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, points.Select(p => colour).ToList());
        mesh.SetTriangles(corners, 0);
        return mesh;
    }

    // The blueprint of the whole: both halves, nothing of its own.
    private static GameObject MakeSandbags(FortificationVisuals.HalfWall halves)
    {
        const string path = Folder + "/Sandbag_Wall_Whole.prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;

        var root = new GameObject("Sandbag_Wall_Whole");
        LODGroup group = root.AddComponent<LODGroup>();
        LOD[] left = halves.left.GetComponent<LODGroup>().GetLODs();
        var lods = new LOD[left.Length];

        for (int i = 0; i < lods.Length; i++)
        {
            var parts = new Renderer[2];

            for (int side = 0; side < 2; side++)
            {
                Renderer from = halves.Model(side == 0).GetComponent<LODGroup>().GetLODs()[i].renderers[0];
                var part = new GameObject(from.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = new Vector3((side * 2 - 1) * BagsLong * 0.25f, 0f, 0f);
                part.GetComponent<MeshFilter>().sharedMesh = from.GetComponent<MeshFilter>().sharedMesh;
                parts[side] = part.GetComponent<MeshRenderer>();
                parts[side].sharedMaterials = from.sharedMaterials;
            }

            lods[i] = new LOD(left[i].screenRelativeTransitionHeight, parts);
        }

        group.SetLODs(lods);
        group.RecalculateBounds();
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[TrenchKit] Made Sandbag_Wall_Whole: " + FortificationManager.SizeOf(made.transform).size.ToString("0.00") + " m");
        return made;
    }

    // ---- The roof ----

    // Two of the pack's bent sheets side by side, long enough to lie on both sides of
    // a trench with a wall on either (3.6 m from face to face).
    private const float RoofLong = BuildRules.RoofUsual;
    private const float RoofRise = 1.35f;       // times as high as the sheet by itself
    private const float RoofLap = 0.07f;

    // Of the bars and poles under it (RoofSupports). Made once, then the user's.
    public static Material RoofIron()
    {
        const string path = Folder + "/Trench Iron.mat";
        var iron = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (iron != null) return iron;
        iron = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.23f, 0.19f, 0.165f) };
        iron.SetFloat("_Smoothness", 0.28f);
        iron.SetFloat("_Metallic", 0.25f);
        AssetDatabase.CreateAsset(iron, path);
        return iron;
    }

    private static GameObject MakeRoof()
    {
        string path = Folder + "/" + Roof + ".prefab", meshes = Folder + "/" + Roof + ".asset";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;

        GameObject sheet = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stylized World War 1 - Western front/Prefabs/Props/Prop_Iron_Sheet_04.prefab");
        Bounds size = FortificationManager.SizeOf(sheet.transform);
        var root = new GameObject(Roof);
        var group = root.AddComponent<LODGroup>();
        LOD[] levels = sheet.GetComponentInChildren<LODGroup>().GetLODs();
        var lods = new LOD[levels.Length];
        string counts = "";
        AssetDatabase.DeleteAsset(meshes);

        for (int i = 0; i < levels.Length; i++)
        {
            var from = (MeshRenderer)levels[i].renderers[0];
            Matrix4x4 own = Matrix4x4.Scale(sheet.transform.localScale) * sheet.transform.worldToLocalMatrix * from.transform.localToWorldMatrix;
            var both = new List<CombineInstance>();

            foreach (float side in new[] { -0.5f, 0.5f })
            {
                Matrix4x4 at = Matrix4x4.TRS(new Vector3(side * (size.size.x - RoofLap), 0f, 0f), Quaternion.identity, new Vector3(1f, RoofRise, RoofLong / size.size.z))
                    * Matrix4x4.Translate(new Vector3(-size.center.x, -size.min.y, -size.center.z));
                both.Add(new CombineInstance { mesh = from.GetComponent<MeshFilter>().sharedMesh, transform = at * own });
            }

            var mesh = new Mesh { name = Roof + "_LOD" + i };
            mesh.CombineMeshes(both.ToArray(), true, true);
            mesh.RecalculateBounds();
            if (i == 0) AssetDatabase.CreateAsset(mesh, meshes); else AssetDatabase.AddObjectToAsset(mesh, meshes);
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = from.sharedMaterials;
            lods[i] = new LOD(levels[i].screenRelativeTransitionHeight, new Renderer[] { part.GetComponent<MeshRenderer>() });
            counts += (i > 0 ? " / " : "") + mesh.triangles.Length / 3;
            if (i == Mathf.Min(2, levels.Length - 1)) part.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        group.SetLODs(lods);
        group.RecalculateBounds();
        AssetDatabase.SaveAssets();
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[TrenchKit] Made " + Roof + ": " + counts + " triangles, " + FortificationManager.SizeOf(made.transform).size.ToString("0.00") + " m");
        return made;
    }

    // ---- The earth behind the planks ----

    private const string EarthPaint = Folder + "/Trench Earth.mat";

    // From post to post; x along the wall, z away from the trench, y from the
    // wall's foot. A sheet of earth between the boards (no daylight through the
    // gaps), up over the edge in a low bank and down into the ground behind.
    private static void MakeEarth(string name, int seed)
    {
        string path = Folder + "/" + name + ".prefab", meshPath = Folder + "/" + name + ".asset";
        Material paint = AssetDatabase.LoadAssetAtPath<Material>(EarthPaint);

        if (paint == null)
        {
            // The dirt the ground round the trenches is painted with.
            TerrainLayer dirt = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Data/Map/Map_Dirt.terrainlayer");
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Trench Earth" };
            paint.SetTexture("_BaseMap", dirt.diffuseTexture);
            paint.SetFloat("_Smoothness", 0f);
            paint.SetFloat("_SpecularHighlights", 0f);
            paint.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            AssetDatabase.CreateAsset(paint, EarthPaint);
        }

        const float half = 1.4225f;
        bool round = name == EarthCorner;
        Vector2[] outline =
        {
            new Vector2(0.02f, 0f), new Vector2(0.02f, 2f), new Vector2(0.2f, 2.08f), new Vector2(0.55f, 2.22f), new Vector2(0.95f, 2.2f),
            new Vector2(1.4f, 2.06f), new Vector2(1.95f, 1.7f)
        };
        float[] across = round ? new[] { -48f, -24f, 0f, 24f, 48f } : new[] { -half, -0.85f, -0.2f, 0.5f, half };   // metres along, or degrees round
        var rng = new System.Random(seed);
        var grid = new Vector3[across.Length, outline.Length];

        for (int i = 0; i < across.Length; i++)
        {
            // Uneven in the middle, the same at both ends: one runs into the next.
            bool end = i == 0 || i == across.Length - 1;

            for (int k = 0; k < outline.Length; k++)
            {
                if (round)
                {
                    float turn = across[i] * Mathf.Deg2Rad;
                    grid[i, k] = new Vector3(Mathf.Sin(turn) * outline[k].x, outline[k].y, Mathf.Cos(turn) * outline[k].x);
                    continue;
                }

                bool loose = !end && k > 1 && k < outline.Length - 1;
                float Off(float most) => loose ? ((float)rng.NextDouble() * 2f - 1f) * most : 0f;
                grid[i, k] = new Vector3(across[i] + Off(0.16f), outline[k].y + Off(0.08f), outline[k].x + Off(0.07f));
            }
        }

        var corners = new List<Vector3>();
        var uv = new List<Vector2>();

        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            foreach (Vector3 p in new[] { a, b, c })
            {
                corners.Add(p);
                uv.Add(new Vector2(p.x, p.z + p.y) / 5f);
            }
        }

        for (int i = 0; i + 1 < across.Length; i++)
        {
            for (int k = 0; k + 1 < outline.Length; k++)
            {
                Vector3 a = grid[i, k], b = grid[i, k + 1], c = grid[i + 1, k], d = grid[i + 1, k + 1];
                Triangle(a, b, c);
                Triangle(c, b, d);
            }
        }

        // Both ends closed: where the next one stands higher or lower the boards
        // would show through. Lit like the top, or the step looks like a dark blade.
        int closedFrom = corners.Count;

        for (int k = 0; k + 1 < outline.Length && !round; k++)
        {
            foreach (int i in new[] { 0, across.Length - 1 })
            {
                Vector3 high = grid[i, k], next = grid[i, k + 1], low = high, foot = next;
                low.y = foot.y = 0f;

                if (i > 0)
                {
                    Triangle(low, high, foot);
                    Triangle(foot, high, next);
                }
                else
                {
                    Triangle(low, foot, high);
                    Triangle(foot, next, high);
                }
            }
        }

        // The mesh is always made anew inside its asset: the map holds on to both.
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        mesh.SetVertices(corners);
        mesh.SetUVs(0, uv);
        mesh.triangles = Enumerable.Range(0, corners.Count).ToArray();
        mesh.RecalculateNormals();
        Vector3[] normals = mesh.normals;
        for (int i = closedFrom; i < normals.Length; i++) normals[i] = new Vector3(0f, 0.97f, 0.24f);

        // The sheet behind the boards too catches the light of the ground above it:
        // where boards are gone it would be a black hole.
        for (int i = 0; i < closedFrom; i++) if (Mathf.Abs(normals[i].y) < 0.2f) normals[i] = (normals[i] + Vector3.up * 1.3f).normalized;
        mesh.normals = normals;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        var root = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(LODGroup));
        root.GetComponent<MeshFilter>().sharedMesh = mesh;
        root.GetComponent<MeshRenderer>().sharedMaterial = paint;
        root.GetComponent<MeshCollider>().sharedMesh = mesh;
        root.GetComponent<LODGroup>().SetLODs(new[] { new LOD(0.012f, new Renderer[] { root.GetComponent<MeshRenderer>() }) });
        root.GetComponent<LODGroup>().RecalculateBounds();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[TrenchKit] Made " + name + ": " + corners.Count / 3 + " triangles");
    }

    // ---- What lies about in it (TrenchDressing) ----

    public const string DressingPath = "Assets/Resources/TrenchDressing.asset";

    // x along the wall, z out from it, both to the middle of the piece; on: stands
    // on the piece named before it with that number; up: hangs at that height.
    private struct Prop
    {
        public string name;
        public float x, z, yaw, up, scale, roll;
        public int on;
    }

    private static Prop P(string name, float x, float z, float yaw = 0f, int on = -1, float up = 0f, float scale = 1f, float roll = 0f)
    {
        return new Prop { name = name, x = x, z = z, yaw = yaw, on = on, up = up, scale = scale, roll = roll };
    }

    private static readonly (string name, Prop[] props)[] Scenes =
    {
        ("Dress_Table", new[]
        {
            P("Prop_Table_01", 0f, 0.46f), P("Prop_Gramophone_01", -0.55f, 0.42f, 25f, 0), P("Prop_Lantern_02", 0.1f, 0.3f, 0f, 0),
            P("Prop_Bottle_02", 0.42f, 0.36f, 0f, 0), P("Prop_Cup_01", 0.6f, 0.55f, 40f, 0), P("Prop_Crate_01_01", 1.35f, 0.4f, 4f)
        }),
        ("Dress_Crates", new[]
        {
            P("Prop_Crate_03_01", -0.45f, 0.3f, 3f), P("Prop_Crate_01_01", 0.4f, 0.32f, -5f), P("Prop_Crate_02_01", -0.4f, 0.3f, -7f, 0),
            P("Prop_Lantern_01", 0.4f, 0.3f, 20f, 1)
        }),
        ("Dress_Brew", new[]
        {
            P("Prop_Crate_02_01", 0f, 0.3f, 4f), P("Prop_TeaPot_01", -0.13f, 0.3f, 130f, 0), P("Prop_Cup_01", 0.16f, 0.2f, 0f, 0),
            P("Prop_Cup_02", 0.19f, 0.4f, 70f, 0), P("Prop_Sandbag_Singles_02", 0.85f, 0.32f, 85f), P("Prop_Bucket_01", -0.7f, 0.28f, 0f)
        }),
        ("Dress_Barrel", new[]
        {
            P("Prop_Barrel_01", -0.7f, 0.36f), P("Prop_Tin_Slatbox_01", 0.1f, 0.32f, -3f), P("Prop_Potatoe_Slatbox_01", 0.85f, 0.32f, 5f)
        }),
        ("Dress_Cards", new[]
        {
            P("Prop_Crate_04", 0f, 0.32f, 90f), P("Prop_Playing_Card_StaK_01", -0.15f, 0.3f, 20f, 0), P("Prop_Playing_Card_02", 0.05f, 0.25f, 50f, 0),
            P("Prop_Playing_Card_05", 0.18f, 0.38f, 110f, 0), P("Prop_Bottle_01", 0.42f, 0.25f, 0f, 0), P("Prop_Sandbag_Singles_01", -0.95f, 0.32f, 90f)
        }),
        ("Dress_Shelf", new[]
        {
            P("Prop_Plank_01", 0f, 0.1f, 0f, -1, 1.25f, 0.5f, 90f), P("Prop_Tin_Stak_01", -0.3f, 0.09f, 0f, 0), P("Prop_Bottle_02", 0.05f, 0.09f, 0f, 0),
            P("Prop_Lantern_02", 0.35f, 0.09f, 0f, 0)
        })
    };

    private static void MakeDressing()
    {
        var kit = AssetDatabase.LoadAssetAtPath<TrenchDressingKit>(DressingPath);

        if (kit == null)
        {
            kit = ScriptableObject.CreateInstance<TrenchDressingKit>();
            AssetDatabase.CreateAsset(kit, DressingPath);
        }

        var scenes = new List<TrenchDressingKit.Scene>();
        bool changed = false;

        foreach ((string name, Prop[] props) in Scenes)
        {
            string path = Folder + "/" + name + ".prefab";
            GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            TrenchDressingKit.Scene known = kit.scenes.FirstOrDefault(s => s.prefab != null && s.prefab == made);

            if (made == null)
            {
                GameObject root = BuildScene(name, props, out float deep);
                made = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
                known = new TrenchDressingKit.Scene { prefab = made, deep = deep };
                changed = true;
                Debug.Log("[TrenchKit] Made " + name + ", " + deep.ToString("0.00") + " m deep");
            }

            scenes.Add(known);
        }

        if (changed || kit.scenes.Length != scenes.Count)
        {
            kit.scenes = scenes.ToArray();
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
        }
    }

    private static GameObject BuildScene(string name, Prop[] props, out float deep)
    {
        var root = new GameObject(name);
        var tops = new List<float>();
        deep = 0f;

        foreach (Prop prop in props)
        {
            string[] found = AssetDatabase.FindAssets(prop.name + " t:Prefab", new[] { "Assets/Stylized World War 1 - Western front/Prefabs" });
            string path = found.Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == prop.name);

            if (path == null)
            {
                Debug.LogWarning("[TrenchKit] No " + prop.name);
                tops.Add(0f);
                continue;
            }

            GameObject piece = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), root.transform);
            piece.name = prop.name;
            piece.transform.localScale *= prop.scale;
            piece.transform.localRotation = Quaternion.Euler(0f, prop.yaw, prop.roll);

            foreach (Collider solid in piece.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(solid);
            }

            // By its own middle, whatever its pivot is.
            Bounds size = Around(piece);
            float foot = prop.on >= 0 ? tops[prop.on] : prop.up;
            piece.transform.localPosition = new Vector3(prop.x - size.center.x, foot - size.min.y, prop.z - size.center.z);
            size = Around(piece);
            tops.Add(size.max.y);
            deep = Mathf.Max(deep, size.max.z);
        }

        return root;
    }

    private static Bounds Around(GameObject piece)
    {
        Renderer[] parts = piece.GetComponentsInChildren<Renderer>(true);
        Bounds all = parts[0].bounds;
        foreach (Renderer part in parts) all.Encapsulate(part.bounds);
        return all;
    }

    // What makes a piece of scenery boards that are built over and leaned on.
    private static void MarkAsBoards(string name)
    {
        string path = Folder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<TrenchBoards>() != null) return;
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        root.AddComponent<TrenchBoards>();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static GameObject Make(string name, System.Func<Dictionary<int, List<CombineInstance>>> pieces, int worn = 0)
    {
        string path = Folder + "/" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;

        Dictionary<int, List<CombineInstance>> levels = pieces();
        Material wood = worn > 0 ? OldWood() : SourceWood();
        var rows = new List<Vector2>();
        var root = new GameObject(name);
        LODGroup group = root.AddComponent<LODGroup>();
        float[] until = { 0.4f, 0.2f, 0.09f, 0.012f };
        var lods = new List<LOD>();
        string counts = "";
        string meshes = Folder + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(meshes);

        foreach (int level in levels.Keys.OrderBy(l => l))
        {
            var mesh = new Mesh { name = name + "_LOD" + level };
            mesh.CombineMeshes(levels[level].ToArray(), true, true);
            mesh.RecalculateBounds();
            Bounds whole = mesh.bounds;
            if (worn > 0) Wear(mesh, worn, rows);
            if (level == 0) AssetDatabase.CreateAsset(mesh, meshes); else AssetDatabase.AddObjectToAsset(mesh, meshes);
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = wood;
            counts += (level > 0 ? " / " : "") + mesh.triangles.Length / 3;
            lods.Add(new LOD(until[level], new Renderer[] { part.GetComponent<MeshRenderer>() }));

            // Solid as a box: men slide along it and catch on no post. A step has a
            // low tread and a ramp: its own are higher than a man takes without a jump.
            if (level == 0 && name == Step)
            {
                MeshCollider ramp = part.AddComponent<MeshCollider>();
                ramp.sharedMesh = Ramp(mesh.bounds, meshes);
            }
            else if (level == 0)
            {
                BoxCollider box = part.AddComponent<BoxCollider>();
                box.center = whole.center;
                box.size = whole.size;
            }
        }

        group.SetLODs(lods.ToArray());
        group.RecalculateBounds();
        AssetDatabase.SaveAssets();
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[TrenchKit] Made " + name + ": " + counts + " triangles");
        return made;
    }

    // A tread he steps on to, 43 degrees up from it, then level to the back.
    private static Mesh Ramp(Bounds step, string asset)
    {
        const float tread = 0.26f, treadDeep = 0.2f;
        float back = step.min.z, front = step.max.z, foot = front - treadDeep, edge = foot - (StepHeight - tread) / Mathf.Tan(43f * Mathf.Deg2Rad);
        Vector2[] outline =
        {
            new Vector2(back, 0f), new Vector2(back, StepHeight), new Vector2(edge, StepHeight), new Vector2(foot, tread), new Vector2(front, tread), new Vector2(front, 0f)
        };
        var corners = new List<Vector3>();
        var triangles = new List<int>();

        // Its outside, each side with corners of its own.
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
            int first = corners.Count;
            corners.Add(new Vector3(step.min.x, a.y, a.x));
            corners.Add(new Vector3(step.max.x, a.y, a.x));
            corners.Add(new Vector3(step.min.x, b.y, b.x));
            corners.Add(new Vector3(step.max.x, b.y, b.x));
            triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }

        // Both ends: from the foot of the back, which sees every corner.
        foreach (float x in new[] { step.min.x, step.max.x })
        {
            int first = corners.Count;
            foreach (Vector2 p in outline) corners.Add(new Vector3(x, p.y, p.x));

            for (int i = 1; i + 1 < outline.Length; i++)
            {
                triangles.AddRange(x < 0f ? new[] { first, first + i + 1, first + i } : new[] { first, first + i, first + i + 1 });
            }
        }

        var ramp = new Mesh { name = "Ramp" };
        ramp.SetVertices(corners);
        ramp.triangles = triangles.ToArray();
        ramp.RecalculateNormals();
        ramp.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(ramp, asset);
        return ramp;
    }

    // ---- Years in the wet ----

    // Lower than the boards of a new wall, which hides them.
    private const float OldHeight = 1.88f;

    public static Material OldWood()
    {
        const string path = Folder + "/Trench Old Wood.mat";
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (wood == null)
        {
            wood = new Material(SourceWood()) { name = "Trench Old Wood" };
            wood.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.76f));
            AssetDatabase.CreateAsset(wood, path);
        }

        return wood;
    }

    // Boards gone, broken off or hanging by one nail, posts rotted short: the same
    // ones on both sides, so that the earth shows through, and the same in every
    // level of detail (rows: where the boards of the first one are).
    private static void Wear(Mesh mesh, int seed, List<Vector2> rows)
    {
        Vector3[] at = mesh.vertices, normals = mesh.normals;
        int[] triangles = mesh.triangles;
        var parent = Enumerable.Range(0, at.Length).ToArray();
        var places = new Dictionary<Vector3Int, int>();

        int Root(int i)
        {
            while (parent[i] != i) i = parent[i] = parent[parent[i]];
            return i;
        }

        // What hangs together is one board or one post.
        for (int i = 0; i < at.Length; i++)
        {
            Vector3Int place = Vector3Int.RoundToInt(at[i] * 400f);
            if (places.TryGetValue(place, out int same)) parent[Root(i)] = Root(same); else places[place] = i;
        }

        for (int i = 0; i < triangles.Length; i += 3)
        {
            parent[Root(triangles[i])] = Root(triangles[i + 1]);
            parent[Root(triangles[i + 1])] = Root(triangles[i + 2]);
        }

        bool first = rows.Count == 0;
        var gone = new HashSet<int>();
        string told = "";

        foreach (IGrouping<int, int> part in Enumerable.Range(0, at.Length).GroupBy(Root))
        {
            int[] corners = part.ToArray();
            Vector3 low = corners.Select(i => at[i]).Aggregate(Vector3.Min), high = corners.Select(i => at[i]).Aggregate(Vector3.Max);
            Vector3 size = high - low, middle = (low + high) * 0.5f;
            if (first) told += " " + size.ToString("0.00");
            bool post = size.x < 0.4f && size.y > 1f, board = size.x > 0.5f && size.y < 0.6f;
            if (!post && !board) continue;

            var here = new Vector2(middle.x, post ? -1f : middle.y);
            int row = rows.FindIndex(r => Vector2.Distance(r, here) < 0.09f);
            if (row < 0) { row = rows.Count; rows.Add(here); }
            var rng = new System.Random(seed * 7919 + row * 131);
            double fate = rng.NextDouble();
            float some = (float)rng.NextDouble(), other = (float)rng.NextDouble();
            bool top = middle.y > OldHeight - 0.35f;

            if (post)
            {
                if (fate > 0.5) continue;
                float cut = high.y - Mathf.Lerp(0.08f, 0.45f, some);
                foreach (int i in corners) if (at[i].y > cut) at[i].y = cut + (at[i].x - middle.x) * Mathf.Lerp(-0.9f, 0.9f, other);
            }
            else if (fate < (top ? 0.45 : 0.13))
            {
                gone.Add(part.Key);
            }
            else if (fate < (top ? 0.75 : 0.34))
            {
                // Broken off, the end ragged.
                bool right = other > 0.5f;
                float stop = right ? Mathf.Lerp(low.x, high.x, Mathf.Lerp(0.3f, 0.75f, some)) : Mathf.Lerp(high.x, low.x, Mathf.Lerp(0.3f, 0.75f, some));

                foreach (int i in corners)
                {
                    if (right ? at[i].x > stop : at[i].x < stop) at[i].x = stop + (at[i].y - middle.y) * (right ? 0.7f : -0.7f);
                }
            }
            else
            {
                // Hanging from one end, a little before the others.
                bool right = other > 0.5f, loose = fate < 0.6;
                float turn = (loose ? Mathf.Lerp(2.5f, 6f, some) : some * 0.9f) * (right ? 1f : -1f);
                Quaternion lean = Quaternion.Euler(0f, 0f, turn);
                var nail = new Vector3(right ? high.x : low.x, middle.y, middle.z);
                Vector3 before = loose ? new Vector3(0f, 0f, middle.z > 0f ? 0.015f : -0.015f) : Vector3.zero;

                foreach (int i in corners)
                {
                    at[i] = nail + lean * (at[i] - nail) + before;
                    normals[i] = lean * normals[i];
                }
            }
        }

        mesh.vertices = at;
        mesh.normals = normals;
        mesh.triangles = Enumerable.Range(0, triangles.Length / 3).Where(t => !gone.Contains(Root(triangles[t * 3])))
            .SelectMany(t => new[] { triangles[t * 3], triangles[t * 3 + 1], triangles[t * 3 + 2] }).ToArray();
        mesh.RecalculateBounds();
        if (first) Debug.Log("[TrenchKit] Worn " + seed + ": " + rows.Count + " boards and posts;" + told);
    }

    private static Material SourceWood()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(Pack + "Env_Trench_01_01.prefab").GetComponentsInChildren<Renderer>()
            .SelectMany(r => r.sharedMaterials).First(m => m.name == Wood);
    }

    // The wooden part of a pack piece, by level of detail: mesh, submesh, where it stands.
    private static IEnumerable<(int level, Mesh mesh, int sub, Matrix4x4 at)> Timber(string piece)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + piece + ".prefab");

        foreach (MeshFilter part in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            int level = part.name[part.name.Length - 1] - '0';
            Material[] paints = part.GetComponent<Renderer>().sharedMaterials;

            for (int sub = 0; sub < paints.Length; sub++)
            {
                if (paints[sub].name == Wood)
                {
                    yield return (level, part.sharedMesh, sub, prefab.transform.worldToLocalMatrix * part.transform.localToWorldMatrix);
                }
            }
        }
    }

    // Planks and posts back to back, with a post at both ends (the pack's has one
    // at the right end only).
    private static Dictionary<int, List<CombineInstance>> Wall(string piece, float height = WallHeight, float apart = 0f, float deep = 1f)
    {
        const float bay = 1.25f, tall = 1.96f;
        var levels = new Dictionary<int, List<CombineInstance>>();
        Matrix4x4 size = Matrix4x4.Scale(new Vector3(WallLength / (2f * bay + 0.18f), height / tall, deep));

        foreach ((int level, Mesh mesh, int sub, Matrix4x4 at) in Timber(piece))
        {
            if (!levels.TryGetValue(level, out List<CombineInstance> list)) levels[level] = list = new List<CombineInstance>();
            Mesh post = PostOf(mesh, sub, at);

            foreach (float turn in new[] { 0f, 180f })
            {
                Matrix4x4 side = size * Matrix4x4.Rotate(Quaternion.Euler(0f, turn, 0f)) * Matrix4x4.Translate(new Vector3(bay, 0f, apart / deep));
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = side * at });
                list.Add(new CombineInstance { mesh = post, transform = side * Matrix4x4.Translate(new Vector3(-2f * bay, 0f, 0f)) });
            }
        }

        return levels;
    }

    // Two sandbag walls, one on the other, with the boards on both sides of them;
    // the upper one looks out over the boards. The bags are pressed together a
    // little: a trench has to have room for one of these on either side.
    private static Dictionary<int, List<CombineInstance>> FilledWall()
    {
        const float boards = 1.92f, bagsHalf = 0.19f, bagsUp = 1.05f;
        Dictionary<int, List<CombineInstance>> levels = Wall("Env_Trench_01_01", boards, bagsHalf - 0.02f, 0.75f);
        GameObject bags = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stylized World War 1 - Western front/Prefabs/Props/Prop_Sandbag_Wall_01.prefab");
        Mesh Bags(int level) => bags.GetComponentsInChildren<MeshFilter>(true).First(part => part.name.EndsWith("LOD" + level)).sharedMesh;
        Vector3 size = Vector3.Scale(new Vector3((WallLength - 0.19f) / 3.04f, bagsUp / 0.95f, bagsHalf / 0.25f), bags.transform.localScale);

        foreach (KeyValuePair<int, List<CombineInstance>> level in levels)
        {
            // The lower one is seen only between the boards.
            Matrix4x4 upper = Matrix4x4.TRS(new Vector3(0f, WallHeight - bagsUp, 0f), Quaternion.Euler(0f, 180f, 0f), size);
            level.Value.Add(new CombineInstance { mesh = Bags(Mathf.Min(level.Key + 1, 3)), transform = upper });
            if (level.Key < 3) level.Value.Add(new CombineInstance { mesh = Bags(3), transform = Matrix4x4.TRS(new Vector3(0f, 0.1f, 0f), Quaternion.identity, size) });
        }

        return levels;
    }

    // The triangles round x 0: the post at the end of the piece.
    private static Mesh PostOf(Mesh mesh, int sub, Matrix4x4 at)
    {
        Vector3[] all = mesh.vertices.Select(v => at.MultiplyPoint3x4(v)).ToArray();
        Vector3[] normals = mesh.normals;
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.GetTriangles(sub);
        var kept = new List<int>();

        for (int i = 0; i < triangles.Length; i += 3)
        {
            // A post's corners are all within its width; a board's run off to one side.
            if (Enumerable.Range(i, 3).All(k => Mathf.Abs(all[triangles[k]].x) < 0.105f) && Enumerable.Range(i, 3).Any(k => all[triangles[k]].x > 0.01f))
            {
                kept.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
            }
        }

        int[] used = kept.Distinct().ToArray();
        var place = new Dictionary<int, int>();
        for (int i = 0; i < used.Length; i++) place[used[i]] = i;
        var post = new Mesh
        {
            vertices = used.Select(i => all[i]).ToArray(),
            normals = used.Select(i => at.MultiplyVector(normals[i]).normalized).ToArray(),
            uv = used.Select(i => uv[i]).ToArray(),
            triangles = kept.Select(i => place[i]).ToArray()
        };
        return post;
    }

    // The pack's step (2.5 m long, 0.56 high, 0.7 deep, its back at z 0) and half
    // of one in front of it. Middle of its foot at the pivot, front to +z.
    private static Dictionary<int, List<CombineInstance>> FireStep()
    {
        var levels = new Dictionary<int, List<CombineInstance>>();
        const float deep = 0.76f, tread = 0.38f;

        foreach ((int level, Mesh mesh, int sub, Matrix4x4 at) in Timber("Env_Trench_Parapet_01"))
        {
            if (!levels.TryGetValue(level, out List<CombineInstance> list)) levels[level] = list = new List<CombineInstance>();
            var middle = Matrix4x4.Translate(new Vector3(1.25f, 0f, 0f));
            float back = -(deep + tread) * 0.5f;
            float across = StepLength / 2.62f * 0.998f, up = StepHeight / 0.555f;
            list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = Matrix4x4.Translate(new Vector3(0f, 0f, back)) * Matrix4x4.Scale(new Vector3(across, up, 1f)) * middle * at });
            list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = Matrix4x4.Translate(new Vector3(0f, 0f, back + deep - 0.02f)) * Matrix4x4.Scale(new Vector3(across * 0.985f, up * TreadShare, tread / 0.74f)) * middle * at });
        }

        return levels;
    }
}
