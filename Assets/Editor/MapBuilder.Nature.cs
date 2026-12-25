using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The map in NatureSetup's dress. Last of all, on the finished map: trees, logs and stones
// where they stand (same place, same solid parts), the last leaves behind the lines, running
// water in the brook, wet mud in the low spots, and what grows and lies on the ground.
// Batch: NatureFromCommandLine does only this, without building the map again.
public static partial class MapBuilder
{
    private const string NoMore = "Env_";

    public static void NatureFromCommandLine()
    {
        var log = new StringBuilder("[Nature]\n");
        NatureSetup.SetUp(log);
        Debug.Log(log.ToString());
        NatureOnlyFromCommandLine();
    }

    // The models as they are.
    public static void NatureOnlyFromCommandLine()
    {
        if (!Repaint()) return;
        Transform root = GameObject.Find(RootName).transform;
        report.Clear();
        DressNature(root);
        PlantGrass();
        UnityEngine.SceneManagement.Scene scene = root.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[MapBuilder] " + report);
        NatureShots();
    }

    public static void NatureShotsFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        Physics.SyncTransforms();
        NatureShots();
    }

    private static void NatureShots()
    {
        string folder = Path.GetFullPath("Builds/nature");
        Directory.CreateDirectory(folder);
        GameObject map = GameObject.Find(RootName);
        Transform[] crowns = map.GetComponentsInChildren<Transform>().Where(t => t.name == NatureSetup.LastLeaves && t.position.z > 150f && t.position.z < 232f).OrderBy(t => Mathf.Abs(t.position.x - 30f)).ToArray();
        Shoot(folder, "map-warm-up", Eye(10f, 60f), Quaternion.identity, 0f);     // the first one has no reflections yet

        // A tree with leaves, from where nothing stands before it.
        void Crown(string name, int number, float far, float up)
        {
            Transform tree = crowns[Mathf.Min(number, crowns.Length - 1)];
            tree.GetComponentInChildren<ParticleSystem>().Simulate(30f, true, true);
            Vector3 at = tree.position + Vector3.up * 2.4f;
            for (int turn = 0; turn < 12; turn++)
            {
                Vector3 from = tree.position + Quaternion.Euler(0f, 200f + turn * 30f, 0f) * Vector3.forward * far;
                from.y = GroundAt(from.x, from.z) + up;
                if (NearTrench(new Vector2(from.x, from.z), 2f) || Physics.CheckSphere(from, 0.8f) || Physics.Linecast(from, at + (from - at).normalized * 1.5f)) continue;
                Shoot(folder, "map-" + name, from, Quaternion.LookRotation(at + Vector3.up * (far * 0.06f) - from), 0f);
                return;
            }
        }

        void Look(string name, Vector3 from, float down, float round) => Shoot(folder, "map-" + name, from, Quaternion.Euler(down, round, 0f), 0f);
        Look("1-brook-west", new Vector3(-58f, GroundAt(-58f, 2f) + 6f, 0f), 16f, 62f);
        Look("2-brook-near", new Vector3(-40.5f, BrookWaterAt(-40.5f) + 1.5f, BrookZ(-40.5f)), 13f, 84f);
        Look("3-canal", new Vector3(56f, CanalWaterY + 1.7f, 1.2f), 8f, 78f);
        Look("4-no-mans-land", Eye(10f, FrontZ - 18f), 1f, 195f);
        Look("5-woods", Eye(-24f, 74f), 5f, 200f);
        Crown("6-last-leaves", 0, 9f, 1.6f);
        Crown("7-behind-the-lines", 5, 16f, 1.6f);
        Look("8-shell-holes", Eye(26f, 84f), 16f, 200f);
        Look("9-canal-above", new Vector3(42f, 46f, 52f), 42f, 180f);
    }

    private static Material BrookWaterMaterial()
    {
        string path = LayerFolder + "/Brook Water.mat";
        Material water = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (water != null) return water;
        water = new Material(CanalWaterMaterial());
        water.SetFloat("_Flow", 0.32f);
        water.SetFloat("_ScumShare", 0.12f);
        water.SetFloat("_Facet", 0.34f);
        water.SetFloat("_Clear", 0.055f);
        water.SetColor("_BaseColor", new Color(0.105f, 0.115f, 0.085f));
        water.SetColor("_Shallow", new Color(0.19f, 0.165f, 0.115f));
        AssetDatabase.CreateAsset(water, path);
        return water;
    }

    private static bool BehindTheLines(Vector2 p) => Mathf.Abs(p.y) > FrontZ + 8f;

    private static void DressNature(Transform root)
    {
        int dressed = 0, leafy = 0;

        foreach (GameObject piece in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(NoMore)).Select(t => t.gameObject).ToArray())
        {
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(piece)) continue;
            string of = Path.GetFileNameWithoutExtension(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(piece)).Replace("_Leafy", "");
            var at = new Vector2(piece.transform.position.x, piece.transform.position.z);

            // Two in five of those that shells have hardly reached.
            float chance = Mathf.Repeat(Mathf.Sin(at.x * 12.99f + at.y * 78.23f) * 43758.55f, 1f);
            bool leaves = NatureSetup.Leafy.Contains(of) && BehindTheLines(at) && chance < 0.42f;
            GameObject dress = NatureSetup.Dressed(of, leaves);
            if (dress == null) continue;
            dressed++;
            leafy += leaves ? 1 : 0;
            if (PrefabUtility.GetCorrespondingObjectFromSource(piece) == dress) continue;
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(piece, dress,
                new PrefabReplacingSettings { objectMatchMode = ObjectMatchMode.ByHierarchy, prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides, changeRootNameToAssetName = false, logInfo = false }, InteractionMode.AutomatedAction);
        }

        foreach (MeshRenderer water in root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Brook Water"))) water.sharedMaterial = BrookWaterMaterial();
        CanalWaterMaterial();
        report.AppendLine("Nature: " + dressed + " trees, logs and stones dressed, " + leafy + " with leaves");
    }

    // ------------------------------------------------------------ the ground

    // Mud that water stands in: the pack's own, darker, shiny where it is low.
    private static TerrainLayer WetLayer()
    {
        TerrainLayer wet = MakeLayer("Map_Wet", PackFolder + "/Terrain/Ground_01.terrainlayer", 6f);
        string path = LayerFolder + "/Map_Wet.png";

        if (!File.Exists(path))
        {
            Texture2D mud = NatureSetup.Readable(wet.diffuseTexture);
            Color[] dots = mud.GetPixels();
            int wide = mud.width, high = mud.height;
            float mean = dots.Average(c => c.grayscale);

            for (int i = 0; i < dots.Length; i++)
            {
                float u = (i % wide) / (float)wide, v = (i / wide) / (float)high;
                float stands = Joined(u, v, 4, 5) * 0.6f + Joined(u, v, 11, 29) * 0.4f;
                float film = Mathf.SmoothStep(0f, 1f, (stands - 0.5f + (mean - dots[i].grayscale) * 1.2f) * 6f);
                Color c = dots[i];
                Color dark = Color.Lerp(c * 0.66f, Color.Lerp(c, new Color(mean, mean, mean) * new Color(1f, 0.96f, 0.88f), 0.6f) * 0.5f, film);
                dark.a = Mathf.Lerp(0.45f, 1f, film);
                dots[i] = dark;
            }

            mud.SetPixels(dots);
            File.WriteAllBytes(path, mud.EncodeToPNG());
            Object.DestroyImmediate(mud);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
        }

        wet.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        wet.normalScale = 0.55f;
        wet.smoothness = 0.56f;        // more and the sun glares in it
        wet.smoothnessSource = TerrainLayerSmoothnessSource.DiffuseAlphaChannel;
        EditorUtility.SetDirty(wet);
        return wet;
    }

    // Noise that joins up with itself, so many cells to the picture.
    private static float Joined(float u, float v, int cells, int shift)
    {
        float x = u * cells, y = v * cells;
        int i = Mathf.FloorToInt(x), k = Mathf.FloorToInt(y);
        float fx = Mathf.SmoothStep(0f, 1f, x - i), fy = Mathf.SmoothStep(0f, 1f, y - k);
        float At(int a, int b) => Mathf.Repeat(Mathf.Sin((a % cells) * 127.1f + (b % cells) * 311.7f + shift * 74.7f) * 43758.547f, 1f);
        return Mathf.Lerp(Mathf.Lerp(At(i, k), At(i + 1, k), fx), Mathf.Lerp(At(i, k + 1), At(i + 1, k + 1), fx), fy);
    }

    // How far the ground here is below what is round it, 0 to 1.
    private static float[,] Hollows(TerrainData data)
    {
        int res = data.heightmapResolution;
        float[,] h = data.GetHeights(0, 0, res, res);
        var low = new float[AlphaRes, AlphaRes];
        float high = data.size.y, cell = data.size.x / (res - 1);
        int near = Mathf.RoundToInt(2.4f / cell), far = Mathf.RoundToInt(5f / cell);

        for (int k = 0; k < AlphaRes; k++)
        {
            for (int i = 0; i < AlphaRes; i++)
            {
                int x = Mathf.RoundToInt((i + 0.5f) / AlphaRes * (res - 1)), z = Mathf.RoundToInt((k + 0.5f) / AlphaRes * (res - 1));
                float At(int dx, int dz) => h[Mathf.Clamp(z + dz, 0, res - 1), Mathf.Clamp(x + dx, 0, res - 1)] * high;
                float here = At(0, 0), inner = (At(near, 0) + At(-near, 0) + At(0, near) + At(0, -near)) * 0.25f, outer = (At(far, 0) + At(-far, 0) + At(0, far) + At(0, -far)) * 0.25f;
                low[k, i] = Mathf.Clamp01(Mathf.Max(inner - here - 0.05f, (outer - here - 0.08f) * 0.8f) / 0.32f);
            }
        }

        return low;
    }

    // What of the ground's mud (and a trench's bare floor) is wet here.
    private static float WetShare(float x, float z, float hollow, float mud, float dirt)
    {
        if (hollow <= 0.01f) return 0f;
        TerrainData data = terrain.terrainData;
        hollow *= Mathf.InverseLerp(26f, 11f, data.GetSteepness((x - terrain.transform.position.x) / data.size.x, (z - terrain.transform.position.z) / data.size.z));     // it runs off a slope
        if (hollow <= 0.01f) return 0f;
        var p = new Vector2(x, z);
        if (bunkerSpots.Any(b => Mathf.Abs(b.x - x) < 6f && Mathf.Abs(b.y - z) < 5f)) return 0f;
        float patches = 0.5f + 0.5f * Fbm(x + 7100f, z + 7300f, 0.11f, 3);
        float wet = Mathf.Clamp01(hollow * 1.15f + (patches - 0.5f) * 1.3f - 0.15f);
        return Mathf.Clamp01(wet * (mud + dirt * (NearTrench(p, 0f) ? 0.55f : 0.15f)));
    }

    // ------------------------------------------------------------ what grows on it

    // The grass is planted (PlantGrass): now the rest, its own dice again.
    private static void PlantUndergrowth(TerrainData data, float[,,] paint, int[][,] layers)
    {
        float cell = data.size.x / GrassCells;
        Vector3 origin = terrain.transform.position;
        var dice = new System.Random(1931);
        string[] names = NatureSetup.OnTheGround;
        int Layer(string name) => System.Array.IndexOf(names, name);
        int reeds = Layer("Reeds"), bramble = Layer("Bramble"), thistle = Layer("Thistle"), leaves = Layer("Fallen_Leaves"), twigs = Layer("Twigs"), clods = Layer("Clods");
        var counts = new int[names.Length];

        // How near the next tree is, the next one with leaves, and how far out of a shell hole.
        float[,] tree = Far(), leafy = Far(), rim = Far();
        float[,] Far() { var f = new float[GrassCells, GrassCells]; for (int k = 0; k < GrassCells; k++) for (int i = 0; i < GrassCells; i++) f[k, i] = 99f; return f; }

        void Stamp(float[,] on, Vector2 at, float reach, float over)
        {
            int left = Mathf.Max(0, (int)((at.x - reach - origin.x) / cell)), right = Mathf.Min(GrassCells - 1, (int)((at.x + reach - origin.x) / cell));
            int low = Mathf.Max(0, (int)((at.y - reach - origin.z) / cell)), high = Mathf.Min(GrassCells - 1, (int)((at.y + reach - origin.z) / cell));
            for (int k = low; k <= high; k++)
                for (int i = left; i <= right; i++)
                    on[k, i] = Mathf.Min(on[k, i], Vector2.Distance(at, new Vector2(origin.x + (i + 0.5f) * cell, origin.z + (k + 0.5f) * cell)) / over);
        }

        GameObject map = GameObject.Find(RootName);

        foreach (Transform t in map.GetComponentsInChildren<Transform>())
        {
            if (!t.name.StartsWith("Env_Tree") || t.name.Contains("LOD")) continue;
            var at = new Vector2(t.position.x, t.position.z);
            Stamp(tree, at, 5f, 1f);
            if (t.Find(NatureSetup.LastLeaves) != null) Stamp(leafy, at, 9f, 1f);
        }

        foreach (Crater c in craters) Stamp(rim, c.center, c.radius * 2f, c.radius);

        for (int k = 0; k < GrassCells; k++)
        {
            for (int i = 0; i < GrassCells; i++)
            {
                double one = dice.NextDouble(), two = dice.NextDouble(), three = dice.NextDouble();
                var p = new Vector2(origin.x + (i + 0.5f) * cell, origin.z + (k + 0.5f) * cell);
                if (p.x < PlayArea.xMin - 90f || p.x > PlayArea.xMax + 90f || p.y < PlayArea.yMin - 60f || p.y > PlayArea.yMax + 60f) continue;
                float steep = data.GetSteepness((i + 0.5f) / GrassCells, (k + 0.5f) / GrassCells);
                if (steep > 42f || NearTrench(p, 0.7f) || LaneDistance(p) < 2f || RoadDistance(p) < 2.6f) continue;

                int ax = Mathf.Clamp((int)((i + 0.5f) / GrassCells * data.alphamapWidth), 0, data.alphamapWidth - 1);
                int az = Mathf.Clamp((int)((k + 0.5f) / GrassCells * data.alphamapHeight), 0, data.alphamapHeight - 1);
                float grass = paint[az, ax, 0], mud = paint[az, ax, 1] + paint[az, ax, 3];
                float thicket = Mathf.PerlinNoise(p.x * 0.055f + 131f, p.y * 0.055f + 77f) * 0.7f + Mathf.PerlinNoise(p.x * 0.23f + 13f, p.y * 0.23f + 153f) * 0.3f;
                float ground = GroundAt(p.x, p.y), over = AboveWater(p, ground);
                var here = new List<(int kind, int count)>();

                bool canal = p.x > CanalWestX + CanalRamp && p.x < CanalEastX - CanalRamp;

                if (over > (canal ? -0.25f : -0.17f) && over < 0.18f && (!canal || Mathf.Abs(p.y - CanalZ) > CanalHalfBed - 1.2f))
                {
                    float stand = Mathf.PerlinNoise(p.x * 0.16f + 61f, p.y * 0.16f + 17f);
                    if (stand > (canal ? 0.5f : 0.38f) && one < (canal ? 0.75 : 0.95)) here.Add((reeds, 1 + (int)(two * (canal ? 2 : 3.6))));
                }
                else if (over < 0f)
                {
                    continue;       // under water
                }

                if (steep < 34f)
                {
                    if (grass > 0.3f && one < Mathf.InverseLerp(0.5f, 0.72f, thicket) * grass * 0.4f) here.Add((bramble, 1));
                    else if (grass + mud * 0.12f > 0.12f && two < Mathf.InverseLerp(0.55f, 0.3f, thicket) * (grass + mud * 0.12f) * 0.3f) here.Add((thistle, 1));
                }

                float leaf = leafy[k, i], near = tree[k, i], u = rim[k, i];
                if (leaf < 7f && three < 1.15f - leaf / 7f) here.Add((leaves, leaf < 3f ? 3 : 1 + (int)(two * 2)));
                else if (near < 4f && grass > 0.5f && three < 0.25) here.Add((leaves, 1));
                if (near < 3.6f && two < 0.24) here.Add((twigs, 1));
                if (u > 0.85f && u < 1.7f && one < 0.36f * Mathf.InverseLerp(1.75f, 1f, u)) here.Add((clods, 1));
                else if (mud > 0.6f && three > 0.975) here.Add((clods, 1));
                if (here.Count == 0) continue;

                if (Physics.Raycast(new Vector3(p.x, ground + 12f, p.y), Vector3.down, out RaycastHit hit, 11.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !(hit.collider is TerrainCollider) && !hit.collider.transform.name.StartsWith("Env_Tree")) continue;

                foreach ((int kind, int count) in here) { layers[kind][k, i] = count; counts[kind] += count; }
            }
        }

        report.AppendLine("Undergrowth: " + string.Join(", ", names.Select((n, i) => n + " " + counts[i]).Skip(3)));
        report.AppendLine("  triangles within " + terrain.detailObjectDistance.ToString("0") + " m: " + string.Join(", ", new[] { new Vector2(20f, 186f), new Vector2(-24f, 74f), new Vector2(45f, 0f), new Vector2(26f, 84f), new Vector2(-38f, 0f) }
            .Select(p => p + " " + Triangles(p, layers) / 1000 + "k")));
    }

    private static int Triangles(Vector2 from, int[][,] layers)
    {
        float cell = terrain.terrainData.size.x / GrassCells, reach = 65f, all = 0f;
        Vector3 origin = terrain.transform.position;
        int[] each = NatureSetup.OnTheGround.Select(n => NatureSetup.OnGround(n).GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3).ToArray();

        for (int k = 0; k < GrassCells; k++)
        {
            for (int i = 0; i < GrassCells; i++)
            {
                if ((new Vector2(origin.x + i * cell, origin.z + k * cell) - from).sqrMagnitude > reach * reach) continue;
                for (int l = 0; l < layers.Length; l++) all += layers[l][k, i] * each[l];
            }
        }

        return (int)all;
    }

    // Metres the ground is above the water it lies at, 9 = at none.
    private static float AboveWater(Vector2 p, float ground)
    {
        if (p.x > CanalWestX && p.x < CanalEastX && Mathf.Abs(p.y - CanalZ) < CanalHalfBed + 2f * CanalBank + CanalRampWidth) return ground - CanalWaterY;
        if (p.x < BrookFromX || p.x > BrookToX || BrookOpen(p.x) < 0.5f || OnSlipway(p.x) || BrookDistance(p.x, p.y) > 5f) return 9f;
        return ground - BrookWaterAt(p.x);
    }
}
