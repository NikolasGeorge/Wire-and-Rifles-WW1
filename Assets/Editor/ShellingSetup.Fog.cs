using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The mist over the map (World/MapMist.cs): Mirza Beig's AERO (the user's from the store, Assets/Mirza, not in the public
// repository). Batch MistFromCommandLine puts it in the game (Resources/Mist.mat) and takes pictures, near and far, with it
// and without (Builds/effect-shots/mist-*.png); FogLooksFromCommandLine = the six looks by number beside none (fog-looks.png),
// changes nothing.
public static partial class ShellingSetup
{
    private const string AeroMaterial = "Assets/Mirza/AERO - Volumetric Fog and Mist/Materials/Volumetric Fog PC.mat", MistPath = "Assets/Resources/Mist.mat";

    // The one of the looks below that is in the game.
    private const int FogLook = 1; // his pick

    // In the game it gets no thicker beyond this many metres, begins only at MapMist.ClearFor, and is
    // this thin (0.016 on the sheet, from the eye on): as on the sheet a man 100 m off was next to gone, through
    // a telescope too, and rifles are good to 100 m, scoped ones to 200; and he wanted it nearer to how the map was.
    private const float MistReach = 110f;
    private const float MistDensity = 0.005f;

    private struct FogPaint
    {
        public string name;
        public float density, top, fade, waves, waveSize, reach, shade; // top = metres over the ground's level that it lies at; shade = how bright it is out of the sun
    }

    private static readonly FogPaint[] FogLooks =
    {
        new FogPaint { name = "thin haze", density = 0.016f, top = 3f, fade = 9f, waves = 1f, waveSize = 0.015f, reach = 120f, shade = 0.5f },
        new FogPaint { name = "low mist, knee high", density = 0.16f, top = 0.1f, fade = 1.2f, waves = 0.7f, waveSize = 0.035f, reach = 90f, shade = 0.7f },
        new FogPaint { name = "only in trenches and holes", density = 0.35f, top = -0.7f, fade = 0.9f, waves = 0.25f, waveSize = 0.05f, reach = 70f, shade = 0.75f },
        new FogPaint { name = "rolling banks, chest high", density = 0.12f, top = 0.5f, fade = 2.2f, waves = 1.6f, waveSize = 0.02f, reach = 100f, shade = 0.6f },
        new FogPaint { name = "morning fog", density = 0.045f, top = 3f, fade = 9f, waves = 1.5f, waveSize = 0.015f, reach = 120f, shade = 0.6f },
        new FogPaint { name = "thin haze, thicker in trenches and holes", density = 0.12f, top = -0.4f, fade = 7f, waves = 0.4f, waveSize = 0.03f, reach = 110f, shade = 0.55f }
    };

    private static void Paint(Material fog, FogPaint look)
    {
        fog.SetFloat("_Enable_Shadow_Colour", 0f);
        fog.SetFloat("_Ambient_Light_Scale", look.shade);
        fog.SetFloat("_Density", look.density);
        fog.SetFloat("_Max_Distance", look.reach);
        fog.SetFloat("_Steps", 48f);
        fog.SetFloat("_Enable_Height_Mask", 1f);
        fog.SetFloat("_Height_Mask_Blend", 1f);
        fog.SetFloat("_Height_Mask_Length", 0f);
        fog.SetFloat("_Height_Mask_Offset", 1.007f + look.top);
        fog.SetFloat("_Height_Mask_Remap_Min", 0f);
        fog.SetFloat("_Height_Mask_Remap_Max", look.fade);
        fog.SetFloat("_Height_Mask_Falloff", 7f);
        fog.SetFloat("_Enable_Height_Mask_Texture", look.waves > 0f ? 1f : 0f);
        fog.SetFloat("_Height_Mask_Texture_Amplitude", look.waves);
        fog.SetFloat("_Height_Mask_Texture_Frequency", look.waveSize);
        fog.SetFloat("_Enable_Anisotropy", 1f);
        fog.SetFloat("_Anisotropy", 0.5f);
        fog.SetFloat("_Anisotropy_Blend", 0.35f);
        fog.SetFloat("_Enable_Main_Light_Self_Shadow", 0f);
        fog.SetFloat("_Enable_Additional_Light_Self_Shadow", 0f);
        fog.SetFloat("_Enable_Adaptive_Probe_Volumes", 0f);
        fog.SetFloat("_Enable_Blur_Texture", 0f);
        fog.SetFloat("_Enable_Height_Gradient", 0f);
        fog.SetFloat("_ENABLE_ADDITIONAL_LIGHTS", 0f);
        fog.DisableKeyword("_ENABLE_ADDITIONAL_LIGHTS");
        fog.DisableKeyword("_ENABLE_ADDITIONAL_LIGHT_SHADOWS");
        fog.EnableKeyword("_ENABLE_MAIN_LIGHT");
        fog.EnableKeyword("_ENABLE_MAIN_LIGHT_SHADOWS");
        fog.EnableKeyword("_ENABLE_AMBIENT_LIGHT");
    }

    // Once made its numbers are the user's to change; again = back to the look above.
    private static Material MistMaterial(FogPaint look, float reach = 0f)
    {
        if (reach > 0f) (look.reach, look.density) = (reach, MistDensity);
        var mist = new Material(AssetDatabase.LoadAssetAtPath<Material>(AeroMaterial)) { name = "Mist" };
        foreach (string unused in new[] { "_Blur_Texture", "_Texture2D", "_CameraBlurTexture", "_CameraCustomTexture" }) mist.SetTexture(unused, null); // or they would come along into the build
        Paint(mist, look);
        return mist;
    }

    public static void MistFromCommandLine()
    {
        Material mist = AssetDatabase.LoadAssetAtPath<Material>(MistPath), made = MistMaterial(FogLooks[FogLook - 1], MistReach);

        if (mist == null)
        {
            AssetDatabase.CreateAsset(mist = made, MistPath);
        }
        else
        {
            mist.shader = made.shader;
            mist.CopyPropertiesFromMaterial(made);
            EditorUtility.SetDirty(mist);
        }

        AssetDatabase.SaveAssets();
        FogShots(mist);
    }

    public static void FogLooksFromCommandLine() => FogShots(null);

    // one: that (1), and as it is on the sheet (2), near and far; null: all six.
    private static void FogShots(Material one)
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        string folder = Path.GetFullPath("Builds/effect-shots");
        Directory.CreateDirectory(folder);
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        Vector3 Ground(float x, float z) => new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y, z);
        Physics.SyncTransforms();
        Vector3 toSun = -Object.FindObjectsByType<Light>().Where(l => l.type == LightType.Directional && l.shadows != LightShadows.None).OrderByDescending(l => l.intensity).First().transform.forward;
        ParticleSystem[] patches = Object.FindObjectsByType<ParticleSystem>().Where(p => p.transform.parent != null && p.transform.parent.name == "Ground Mist").ToArray();
        foreach (ParticleSystem patch in patches) patch.Simulate(20f, true, true);
        TrenchView(terrain, out Vector3 trenchEye, out Quaternion trenchTurn);
        var views = new System.Collections.Generic.List<(string name, Vector3 at, Quaternion turn, float view)>
        {
            ("field", Ground(45f, 112f) + Vector3.up * 1.7f, Quaternion.Euler(2f, 185f, 0f), 60f), ("trench", trenchEye, trenchTurn, 60f),
            ("sun", Ground(0f, 98f) + Vector3.up * 1.7f, Quaternion.Euler(-4f, Mathf.Atan2(toSun.x, toSun.z) * Mathf.Rad2Deg, 0f), 60f)
        };

        if (one != null)
        {
            // Men 50, 100, 150 and 200 m off, beside each other, where one sees them all: from the hip, over a rifle's sights and through a telescope.
            var away = new (float metres, float aside)[] { (50f, -2.6f), (100f, -0.9f), (150f, 0.9f), (200f, 2.6f) };
            var dice = new System.Random(5);
            Vector3 eye = Vector3.zero;
            float way = 0f;
            Vector3 Feet(int man) { Vector3 to = eye + Quaternion.Euler(0f, way + away[man].aside, 0f) * Vector3.forward * away[man].metres; return Ground(to.x, to.z); }

            for (int tries = 0; tries < 60000; tries++)
            {
                eye = Ground(-45f + 180f * (float)dice.NextDouble(), -230f + 460f * (float)dice.NextDouble()) + Vector3.up * 1.7f;
                way = 360f * (float)dice.NextDouble();
                if (Enumerable.Range(0, away.Length).All(m => !Physics.Linecast(eye, Feet(m) + Vector3.up * 0.7f) && !Physics.Linecast(eye, Feet(m) + Vector3.up * 1.6f))) break;
                way = -1f;
            }

            Debug.Log("[Shelling] men seen from " + eye + " along " + way);

            for (int m = 0; m < away.Length; m++)
            {
                GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stylized World War 1 - Western front/Prefabs/Characters/Cha_Soldier_Ger_01.prefab"));
                man.transform.SetPositionAndRotation(Feet(m), Quaternion.Euler(0f, way + 180f, 0f));
                foreach (LODGroup group in man.GetComponentsInChildren<LODGroup>()) group.ForceLOD(0);
            }

            foreach ((string name, float view) in new[] { ("hip", 50f), ("sights", 20f), ("scope", 5f) }) views.Add((name, eye, Quaternion.Euler(0.4f, way, 0f), view));
        }

        void Take(string file, (string name, Vector3 at, Quaternion turn, float view) v) { ShotView = v.view; Shoot(folder + "/" + file + v.name + ".png", v.at, v.turn); ShotView = 60f; }
        Take(one != null ? "mist-0-" : "fog-0-", views[0]); // the first one has black tanks and blue roofs
        int last = one != null ? 2 : FogLooks.Length;

        for (int look = 0; look <= last; look++)
        {
            bool none = look == 0;
            foreach (ParticleSystem patch in patches) patch.GetComponent<ParticleSystemRenderer>().enabled = none;
            MapMist.NoneWithin = one != null && look == 1 ? MapMist.ClearFor : 0f;
            if (MapMist.Install(none ? null : one == null ? MistMaterial(FogLooks[look - 1]) : look == 1 ? one : MistMaterial(FogLooks[FogLook - 1])) == none) Debug.LogError("[Shelling] mist " + look + " is not as it should be");
            foreach (var v in views) Take((one != null ? "mist-" : "fog-") + look + "-", v);
            Debug.Log("[Shelling] FOG COST " + (none ? "none" : FogLooks[(one != null ? FogLook : look) - 1].name + (one != null && look == 2 ? ", as on the sheet" : "")) + ": " + string.Join(", ", views.Take(3).Select(v => v.name + " " + FogTook(v.at, v.turn).ToString("0.00") + " ms")));
        }

        MapMist.Install(null);
        MapMist.NoneWithin = MapMist.ClearFor;
        FogSheet(folder, one != null ? "mist" : "fog", last + 1, views.Select(v => v.name).ToArray());
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // nothing saved
        EditorApplication.Exit(0);
    }

    // Eyes of a man on the floor of the front trench at its deepest near the middle, along it.
    private static void TrenchView(Terrain terrain, out Vector3 eye, out Quaternion turn)
    {
        float High(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        var floor = new Vector2(45f, 144f);
        for (float x = 20f; x < 70f; x += 0.5f)
        for (float z = 136f; z < 152f; z += 0.5f) if (High(x, z) < High(floor.x, floor.y) - 0.02f) floor = new Vector2(x, z);
        eye = new Vector3(floor.x, High(floor.x, floor.y) + 1.6f, floor.y);
        float best = float.MaxValue, way = 0f;
        for (int a = 0; a < 360; a += 10)
        {
            float sum = 0f;
            for (float d = 1f; d < 16f; d += 1f) sum += High(eye.x + Mathf.Sin(a * Mathf.Deg2Rad) * d, eye.z + Mathf.Cos(a * Mathf.Deg2Rad) * d);
            if (sum < best) (best, way) = (sum, a);
        }

        turn = Quaternion.Euler(5f, way, 0f);
        Debug.Log("[Shelling] trench view from " + eye + " along " + way);
    }

    // One picture at 1920 x 1080, read back; the middle of 30.
    private static double FogTook(Vector3 at, Quaternion turn)
    {
        Camera camera = new GameObject("FogCostCamera").AddComponent<Camera>();
        camera.fieldOfView = 50f;
        camera.farClipPlane = 1500f;
        camera.transform.SetPositionAndRotation(at, turn);
        var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        camera.targetTexture = target;
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        var took = new double[30];

        for (int i = -5; i < 30; i++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            camera.Render();
            RenderTexture.active = target;
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            if (i >= 0) took[i] = watch.Elapsed.TotalMilliseconds;
        }

        RenderTexture.active = null;
        camera.targetTexture = null;
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(pixel);
        return took.OrderBy(t => t).ElementAt(15);
    }

    // One row a look, its number at the left; 0 = without.
    private static void FogSheet(string folder, string of, int rows, string[] shown)
    {
        const int wide = 640, high = 360, gap = 6;
        var sheet = new Texture2D(shown.Length * (wide + gap), rows * (high + gap), TextureFormat.RGB24, false);
        sheet.SetPixels(new Color[sheet.width * sheet.height]);

        for (int n = 0; n < rows; n++)
        for (int v = 0; v < shown.Length; v++)
        {
            var full = new Texture2D(2, 2);
            full.LoadImage(File.ReadAllBytes(folder + "/" + of + "-" + n + "-" + shown[v] + ".png"));
            int left = v * (wide + gap), bottom = sheet.height - n * (high + gap) - high;

            for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++) sheet.SetPixel(left + x, bottom + y, full.GetPixelBilinear((x + 0.5f) / wide, (y + 0.5f) / high));

            if (v > 0) continue;
            // 3 x 5 dots a figure.
            string figure = new[] { "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001", "111100111001111", "111100111101111" }[n];

            for (int y = 0; y < 62; y++)
            for (int x = 0; x < 42; x++)
            {
                int dx = (x - 6) / 10, dy = (y - 6) / 10;
                bool on = x >= 6 && y >= 6 && dx < 3 && dy < 5 && figure[dy * 3 + dx] == '1';
                sheet.SetPixel(left + x, bottom + high - 1 - y, on ? Color.white : Color.black);
            }
        }

        sheet.Apply();
        File.WriteAllBytes(folder + "/" + of + "-looks.png", sheet.EncodeToPNG());
    }
}
