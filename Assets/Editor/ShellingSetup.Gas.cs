using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.ParticleSystem;

// The look of the gas (Shaders/GasPuff, GasLayer): the noise that eats into it, the ball its puffs are drawn
// in, its colours. Batch GasFromCommandLine puts it in the game and takes pictures (Builds/effect-shots/gas-*.png);
// GasLooksFromCommandLine = the six looks by number side by side (gas-looks.png); nothing is made anew.
public static partial class ShellingSetup
{
    private const string GasMaterialPath = "Assets/Data/Ambience/GasCloud.mat", GasLayerPath = "Assets/Data/Ambience/GasLayer.mat",
        GasNoisePath = "Assets/Data/Ambience/GasNoise.asset", GasBallPath = "Assets/Data/Ambience/GasBall.asset";

    // The looks to pick from; GasLook is the one in the game.
    private const int GasLook = 1; // his pick

    private struct GasPaint
    {
        public Color light, mid, shade;
        public float density, billow, wisp, flat, erode, wisps, soft, relief, tones;
    }

    private static readonly GasPaint[] GasLooks =
    {
        // 1: a soft, thick haze. 2: billows. 3: wisps that creep. 4: painted, in three tones. 5: chlorine, green. 6: mustard, brown.
        new GasPaint { light = Rgb(0.76f, 0.74f, 0.38f), mid = Rgb(0.58f, 0.59f, 0.27f), shade = Rgb(0.36f, 0.4f, 0.17f), density = 0.6f, billow = 5f, wisp = 2f, flat = 1.5f, erode = 0.5f, wisps = 0.3f, soft = 0.8f, relief = 1.2f, tones = 0f },
        new GasPaint { light = Rgb(0.78f, 0.75f, 0.45f), mid = Rgb(0.57f, 0.57f, 0.29f), shade = Rgb(0.33f, 0.36f, 0.17f), density = 1.3f, billow = 3.6f, wisp = 1.3f, flat = 1.2f, erode = 0.85f, wisps = 0.4f, soft = 0.4f, relief = 2f, tones = 0.1f },
        new GasPaint { light = Rgb(0.74f, 0.74f, 0.42f), mid = Rgb(0.52f, 0.55f, 0.26f), shade = Rgb(0.28f, 0.33f, 0.15f), density = 0.9f, billow = 5f, wisp = 1.6f, flat = 2.6f, erode = 1f, wisps = 0.6f, soft = 0.5f, relief = 1.8f, tones = 0f },
        new GasPaint { light = Rgb(0.8f, 0.78f, 0.36f), mid = Rgb(0.57f, 0.58f, 0.23f), shade = Rgb(0.33f, 0.37f, 0.13f), density = 2.2f, billow = 4f, wisp = 1.6f, flat = 1.2f, erode = 0.75f, wisps = 0.2f, soft = 0.12f, relief = 2.4f, tones = 1f },
        new GasPaint { light = Rgb(0.67f, 0.77f, 0.42f), mid = Rgb(0.41f, 0.55f, 0.25f), shade = Rgb(0.17f, 0.29f, 0.12f), density = 1.3f, billow = 3.6f, wisp = 1.3f, flat = 1.4f, erode = 0.8f, wisps = 0.4f, soft = 0.4f, relief = 2.4f, tones = 0.2f },
        new GasPaint { light = Rgb(0.78f, 0.67f, 0.36f), mid = Rgb(0.56f, 0.46f, 0.2f), shade = Rgb(0.29f, 0.24f, 0.11f), density = 1.3f, billow = 3.6f, wisp = 1.3f, flat = 1.4f, erode = 0.8f, wisps = 0.4f, soft = 0.4f, relief = 2.4f, tones = 0.2f }
    };

    private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

    private static void Paint(Material gas, GasPaint look)
    {
        gas.SetColor("_LightColor", look.light);
        gas.SetColor("_MidColor", look.mid);
        gas.SetColor("_ShadeColor", look.shade);
        gas.SetFloat("_Density", look.density);
        gas.SetFloat("_Billow", look.billow);
        gas.SetFloat("_Wisp", look.wisp);
        gas.SetFloat("_Flat", look.flat);
        gas.SetFloat("_Erode", look.erode);
        gas.SetFloat("_WispShare", look.wisps);
        gas.SetFloat("_Soft", look.soft);
        gas.SetFloat("_Relief", look.relief);
        gas.SetFloat("_Tones", look.tones);
    }

    // Once it has this shader its colours are the user's to change; again = back to the look above.
    private static Material GasMaterial(bool again = false)
    {
        Shader shader = Shader.Find("Wire and Warfare/Gas Puff");
        Material gas = AssetDatabase.LoadAssetAtPath<Material>(GasMaterialPath);

        if (gas == null)
        {
            gas = new Material(shader);
            AssetDatabase.CreateAsset(gas, GasMaterialPath);
            again = true;
        }

        if (gas.shader != shader)
        {
            float opacity = gas.GetFloat("_Opacity"); // his
            gas.shader = shader;
            gas.SetFloat("_Opacity", opacity);
            again = true;
        }

        if (again)
        {
            Paint(gas, GasLooks[GasLook - 1]);
        }

        gas.enableInstancing = true; // or a build leaves out the only way its puffs are drawn
        gas.SetTexture("_Noise", GasNoise());
        EditorUtility.SetDirty(gas);
        return gas;
    }

    // Also puts back what a prefab from before had.
    private static void Soften(GasCloud cloud)
    {
        Material layer = AssetDatabase.LoadAssetAtPath<Material>(GasLayerPath);

        if (layer == null)
        {
            layer = new Material(Shader.Find("Wire and Warfare/Gas Layer"));
            AssetDatabase.CreateAsset(layer, GasLayerPath);
        }

        cloud.layer = layer;
        ParticleSystemRenderer renderer = cloud.puffs.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = GasMaterial();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = GasBall();
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.enableGPUInstancing = true;
        // As many numbers a puff as the shader reckons with (DefaultParticleInstanceData): none of its own.
        var written = new SerializedObject(renderer);
        written.FindProperty("m_UseCustomVertexStreams").boolValue = false;
        written.ApplyModifiedPropertiesWithoutUndo();
        ColorOverLifetimeModule there = cloud.puffs.colorOverLifetime; // how much of it is there yet, or still
        there.enabled = true;
        there.color = new MinMaxGradient(new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f) }, alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.84f), new GradientAlphaKey(0f, 1f) } });
        cloud.spacing = 4.3f;
        cloud.size = new Vector2(8.5f, 11f);
        cloud.lowSize = new Vector2(4.8f, 6.4f);
        cloud.grenadeScale = 0.45f;
        cloud.grenadeHigh = 1.05f;
        RotationOverLifetimeModule turn = cloud.puffs.rotationOverLifetime; // round and without a face
        turn.enabled = false;
        EditorUtility.SetDirty(renderer);
        EditorUtility.SetDirty(cloud.puffs);
        EditorUtility.SetDirty(cloud);
    }

    // 80 faces just round a ball a metre across.
    private static Mesh GasBall()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(GasBallPath);
        if (mesh != null) return mesh;
        Vector3[] rough = PuffMesh().vertices;
        var corners = new List<Vector3>();
        var order = new int[rough.Length];

        for (int i = 0; i < rough.Length; i++)
        {
            Vector3 at = rough[i].normalized * 0.535f;
            int known = corners.FindIndex(c => (c - at).sqrMagnitude < 1e-6f);
            if (known < 0) { known = corners.Count; corners.Add(at); }
            order[i] = known;
        }

        mesh = new Mesh { name = "GasBall" };
        mesh.SetVertices(corners);
        mesh.SetTriangles(order, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        float least = float.MaxValue;
        for (int i = 0; i < order.Length; i += 3) least = Mathf.Min(least, new Plane(corners[order[i]], corners[order[i + 1]], corners[order[i + 2]]).GetDistanceToPoint(Vector3.zero) is float d ? Mathf.Abs(d) : 0f);
        Debug.Log("[Shelling] gas ball: " + corners.Count + " corners, its faces " + least.ToString("0.000") + " from the middle (0.5 at least)");
        AssetDatabase.CreateAsset(mesh, GasBallPath);
        return mesh;
    }

    // 64 x 64 x 64, goes on without a seam. Red: billows, four a side (0 in the middle of one, 1 in the
    // creases). Green: wisps, eight a side.
    private static Texture3D GasNoise()
    {
        Texture3D noise = AssetDatabase.LoadAssetAtPath<Texture3D>(GasNoisePath);
        if (noise != null) return noise;
        const int size = 64;
        var dice = new System.Random(1915);

        // The distance to the nearest of a cloud of points, one in each of n x n x n boxes.
        float[] Cells(int n)
        {
            var points = new Vector3[n * n * n];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector3((float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble());
            var made = new float[size * size * size];

            for (int z = 0, at = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++, at++)
            {
                Vector3 p = new Vector3(x, y, z) * ((float)n / size);
                int bx = (int)p.x, by = (int)p.y, bz = (int)p.z;
                float nearest = 9f;

                for (int k = 0; k < 27; k++)
                {
                    int cx = bx + k % 3 - 1, cy = by + k / 3 % 3 - 1, cz = bz + k / 9 - 1;
                    Vector3 other = points[(cx + n) % n + n * ((cy + n) % n + n * ((cz + n) % n))] + new Vector3(cx, cy, cz);
                    nearest = Mathf.Min(nearest, (other - p).sqrMagnitude);
                }

                made[at] = Mathf.Sqrt(nearest);
            }

            return made;
        }

        // Perlin's: slopes in the corners of n x n x n boxes.
        float[] Slopes(int n)
        {
            var slopes = new Vector3[n * n * n];
            for (int i = 0; i < slopes.Length; i++) slopes[i] = new Vector3((float)dice.NextDouble() - 0.5f, (float)dice.NextDouble() - 0.5f, (float)dice.NextDouble() - 0.5f).normalized;
            var made = new float[size * size * size];
            float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

            for (int z = 0, at = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++, at++)
            {
                Vector3 p = new Vector3(x, y, z) * ((float)n / size);
                int bx = (int)p.x, by = (int)p.y, bz = (int)p.z;
                float sum = 0f;

                for (int k = 0; k < 8; k++)
                {
                    int cx = bx + (k & 1), cy = by + (k >> 1 & 1), cz = bz + (k >> 2);
                    Vector3 off = p - new Vector3(cx, cy, cz);
                    float weight = (1f - Ease(Mathf.Abs(off.x))) * (1f - Ease(Mathf.Abs(off.y))) * (1f - Ease(Mathf.Abs(off.z)));
                    sum += weight * Vector3.Dot(off, slopes[cx % n + n * (cy % n + n * (cz % n))]);
                }

                made[at] = sum;
            }

            return made;
        }

        // Spread evenly from 0 to 1, but for the few at the ends.
        float[] Spread(float[] of)
        {
            var sorted = (float[])of.Clone();
            System.Array.Sort(sorted);
            float low = sorted[of.Length / 50], high = sorted[of.Length - of.Length / 50 - 1];
            for (int i = 0; i < of.Length; i++) of[i] = Mathf.InverseLerp(low, high, of[i]);
            return of;
        }

        float[] large = Cells(4), middling = Cells(8), fine = Cells(16), smooth = Slopes(4), bent = Slopes(8), bentFine = Slopes(16);
        var red = new float[large.Length];
        var green = new float[large.Length];

        for (int i = 0; i < red.Length; i++)
        {
            red[i] = large[i] * 0.62f + middling[i] * 0.24f + fine[i] * 0.08f - smooth[i] * 0.35f;
            green[i] = middling[i] * 0.45f + fine[i] * 0.2f - Mathf.Abs(bent[i]) * 0.9f - Mathf.Abs(bentFine[i]) * 0.35f;
        }

        Spread(red);
        Spread(green);
        noise = new Texture3D(size, size, size, TextureFormat.RG16, true) { name = "GasNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        var pixels = new Color[red.Length];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(red[i], green[i], 0f);
        noise.SetPixels(pixels);
        noise.Apply(true, false);
        AssetDatabase.CreateAsset(noise, GasNoisePath);
        return noise;
    }

    public static void GasFromCommandLine()
    {
        SetUpStrikeKinds();
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(CloudFolder + "/GasCloud.prefab");
        Soften(made.GetComponent<GasCloud>());
        PrefabUtility.SavePrefabAsset(made);
        GasMaterial(true);
        AssetDatabase.SaveAssets();
        GasShots(new[] { GasLook }, true);
    }

    public static void GasLooksFromCommandLine() => GasShots(new[] { 1, 2, 3, 4, 5, 6 }, false);

    // A barrage on the Allied front trench from behind it, from in the trench and from above, and a grenade with
    // posts as tall as a man 4 m to either side and one in it.
    private static void GasShots(int[] looks, bool measure)
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        string folder = Path.GetFullPath("Builds/effect-shots");
        Directory.CreateDirectory(folder);
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        Vector3 Ground(float x, float z) => new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y, z);
        Physics.SyncTransforms();
        GasLayer.Install();
        GasCloud prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>().gasCloud;

        foreach (Vector3 offset in new[] { new Vector3(4f, 0f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.8f, 0f, 1f), new Vector3(0f, 0f, -7f) })
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            post.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            post.transform.position = Ground(45f + offset.x, 90f + offset.z) + Vector3.up * 0.9f;
        }

        GasField.ClearAll();
        GasCloud Lay(GasField field, float seconds, Material paint)
        {
            GasCloud gas = GasCloud.Show(prefab, field);
            if (paint != null) gas.puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = paint;
            gas.StepTo(-1f);

            for (float t = 0f; t < seconds; t += 0.25f)
            {
                gas.StepTo(t);
                gas.puffs.Simulate(0.25f, false, false, false);
            }

            return gas;
        }

        GasField barrage = GasField.Add(StrikeType.Gas, Ground(45f, 144f), Vector3.forward, 7, 0f), grenade = GasField.Release(Ground(45f, 90f), Team.AlliedPowers, 0, 0f);
        var views = new (string name, Vector3 at, Quaternion turn)[]
        {
            ("barrage", Ground(52f, 185f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 190f, 0f)), ("trench", Ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 100f, 0f)),
            ("grenade", Ground(45f, 102f) + Vector3.up * 1.7f, Quaternion.Euler(3f, 180f, 0f)), ("grenade-in", Ground(45f, 92f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 160f, 0f)), ("above", Ground(45f, 144f) + new Vector3(0f, 150f, 110f), Quaternion.Euler(55f, 180f, 0f))
        };

        Shoot(folder + "/gas-barrage.png", views[0].at, views[0].turn); // the first one has black tanks and blue roofs

        foreach (int look in looks)
        {
            var paint = new Material(prefab.puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if (looks.Length > 1) Paint(paint, GasLooks[look - 1]);
            GasCloud large = Lay(barrage, 28f, paint), small = Lay(grenade, 6f, paint);
            Debug.Log("[Shelling] gas look " + look + ": puffs " + large.puffs.particleCount + ", grenade " + small.puffs.particleCount);
            string start = folder + "/gas-" + (looks.Length > 1 ? "look" + look + "-" : "");
            for (int v = 0; v < views.Length; v++) Shoot(start + views[v].name + ".png", views[v].at, views[v].turn);
            if (measure) MeasureGas(views, large, small);
            large.Forget();
            small.Forget();
        }

        if (looks.Length > 1) GasSheet(folder, looks, new[] { "barrage", "grenade" });
        GasField.ClearAll();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // nothing saved
    }

    // What it costs at 1920 x 1080: 30 pictures with it and without, each read back.
    private static void MeasureGas((string name, Vector3 at, Quaternion turn)[] views, params GasCloud[] clouds)
    {
        Camera camera = new GameObject("GasCostCamera").AddComponent<Camera>();
        camera.fieldOfView = 50f;
        camera.farClipPlane = 1500f;
        var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        camera.targetTexture = target;
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);

        double Took(bool shown)
        {
            foreach (GasCloud cloud in clouds) cloud.puffs.GetComponent<ParticleSystemRenderer>().enabled = shown;
            double all = 0;

            for (int i = 0; i < 35; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                camera.Render();
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                if (i >= 5) all += watch.Elapsed.TotalMilliseconds;
            }

            RenderTexture.active = null;
            return all / 30;
        }

        foreach ((string name, Vector3 at, Quaternion turn) in views)
        {
            camera.transform.SetPositionAndRotation(at, turn);
            double without = Took(false), with = Took(true);
            Debug.Log("[Shelling] GAS COST " + name + ": " + without.ToString("0.00") + " ms without, " + with.ToString("0.00") + " with (" + SystemInfo.graphicsDeviceName + ")");
        }

        camera.targetTexture = null;
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(target);
    }

    // One column a look, its number in the corner; three across.
    private static void GasSheet(string folder, int[] looks, string[] shown)
    {
        const int wide = 640, high = 360, gap = 6, across = 3;
        int rows = (looks.Length + across - 1) / across, cellHigh = high * shown.Length + gap * 3;
        var sheet = new Texture2D(across * (wide + gap), rows * cellHigh, TextureFormat.RGB24, false);
        sheet.SetPixels(new Color[sheet.width * sheet.height]);

        for (int n = 0; n < looks.Length; n++)
        for (int v = 0; v < shown.Length; v++)
        {
            var full = new Texture2D(2, 2);
            full.LoadImage(File.ReadAllBytes(folder + "/gas-look" + looks[n] + "-" + shown[v] + ".png"));
            int left = n % across * (wide + gap), bottom = sheet.height - n / across * cellHigh - (v + 1) * high;

            for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++) sheet.SetPixel(left + x, bottom + y, full.GetPixelBilinear((x + 0.5f) / wide, (y + 0.5f) / high));

            if (v > 0) continue;
            // 3 x 5 dots a figure.
            string figure = new[] { "010110010010111", "111001111100111", "111001111001111", "101101111001001", "111100111001111", "111100111101111" }[looks[n] - 1];

            for (int y = 0; y < 62; y++)
            for (int x = 0; x < 42; x++)
            {
                int dx = (x - 6) / 10, dy = (y - 6) / 10;
                bool on = x >= 6 && y >= 6 && dx < 3 && dy < 5 && figure[dy * 3 + dx] == '1';
                sheet.SetPixel(left + x, bottom + high - 1 - y, on ? Color.white : Color.black);
            }
        }

        sheet.Apply();
        File.WriteAllBytes(folder + "/gas-looks.png", sheet.EncodeToPNG());
    }
}
