using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.ParticleSystem;

// Builds "Ambience (generated)" in the Test Area: the cloud layer over the
// sky, smoke rising from ruins in the map and far off, low mist in no man's
// land and the canal, ash round the camera, shell bursts on the skyline,
// observation balloons behind each line and crows over the dead woods. The
// timed parts (distant gun glows, skyline bursts) are FrontAmbience on the root.
//
// Tools > Wire and Warfare > Set Up Ambience, or batch:
//   -executeMethod AmbienceSetup.RunFromCommandLine
// which renders Builds/ambience-shots/*.png. The map builder runs Apply after
// every rebuild. Everything under the root is rebuilt each run: tune the
// values here.
public static class AmbienceSetup
{
    private const string ScenePath = "Assets/Test Area.unity";
    private const string Folder = "Assets/Data/Ambience";
    public const string RootName = "Ambience (generated)";
    private const string MapRootName = "Map (generated)";
    private const string PackMaterials = "Assets/Stylized World War 1 - Western front/Materials/";
    private const string BalloonPath = "Assets/Stylized World War 1 - Western front/Prefabs/Environments/Env_Barrage_Balloon_01.prefab";
    private const float CenterX = 45f;

    private static Terrain terrain;

    [MenuItem("Tools/Wire and Warfare/Set Up Ambience")]
    public static void SetUpFromMenu()
    {
        var report = new StringBuilder("Ambience\n");
        Apply(report);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log(report.ToString());
    }

    public static void RunFromCommandLine()
    {
        var report = new StringBuilder("Ambience\n");
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Apply(report);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Shots();
        Debug.Log(report.ToString());
    }

    public static void Apply(StringBuilder report)
    {
        report ??= new StringBuilder();
        terrain = Object.FindAnyObjectByType<Terrain>();

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/Data", "Ambience");
        }

        Texture smokeTexture = PuffTexture();
        Texture ashTexture = AssetDatabase.LoadAssetAtPath<Material>(PackMaterials + "World_War_1_Ash.mat")?.mainTexture ?? smokeTexture;
        Material smoke = ParticleMaterial("AmbienceSmoke", smokeTexture, 2f, 1f, 4f);
        Material mist = ParticleMaterial("AmbienceMist", smokeTexture, 3f, 1.5f, 7f);
        Material ash = ParticleMaterial("AmbienceAsh", ashTexture, 0f, 0.3f, 1.2f);
        Material crow = CrowMaterial();
        Material clouds = CloudMaterial();

        GameObject old = GameObject.Find(RootName);

        if (old != null)
        {
            Object.DestroyImmediate(old);
        }

        var root = new GameObject(RootName);
        FrontAmbience front = root.AddComponent<FrontAmbience>();

        BuildClouds(root.transform, clouds);
        front.ash = BuildAsh(root.transform, ash);
        front.horizonBursts = BuildHorizonBursts(root.transform, smoke);
        int columns = BuildSmokeColumns(root.transform, smoke);
        int mists = BuildMist(root.transform, mist);
        int balloons = BuildBalloons(root.transform);
        int flocks = BuildCrows(root.transform, crow);

        report.AppendLine("Ambience: cloud layer, ash, horizon bursts, " + columns + " smoke columns, " + mists
            + " mist patches, " + balloons + " balloons, " + flocks + " crow flocks under " + RootName);
    }

    // ---------------------------------------------------------------- pieces

    private static void BuildClouds(Transform root, Material material)
    {
        var go = new GameObject("Cloud Layer");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(CenterX, 0f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = DomeMesh();
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static ParticleSystem BuildAsh(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Ash", Vector3.up * 5f, material);
        MainModule main = ps.main;
        main.prewarm = true;
        main.startLifetime = new MinMaxCurve(7f, 11f);
        main.startSpeed = 0f;
        main.startSize = new MinMaxCurve(0.035f, 0.08f);
        main.startRotation = new MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new MinMaxGradient(new Color(0.18f, 0.17f, 0.16f, 0.9f), new Color(0.62f, 0.61f, 0.58f, 0.85f));
        main.maxParticles = 500;

        EmissionModule emission = ps.emission;
        emission.rateOverTime = 45f;
        ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(36f, 10f, 36f);

        Velocity(ps, 0.5f, -0.3f, 0.15f);
        NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.3f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new MinMaxCurve(-2f, 2f);
        Fade(ps, 0.1f, 0.85f, 1f);
        Sheet(ps, 3, new MinMaxCurve(0f, 0.99f));
        return ps;
    }

    private static ParticleSystem BuildHorizonBursts(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Horizon Bursts", Vector3.zero, material);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(9f, 14f);
        main.startSpeed = 0f;
        main.startSize = new MinMaxCurve(16f, 34f);
        main.startRotation = new MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new MinMaxGradient(new Color(0.42f, 0.38f, 0.33f, 0.7f), new Color(0.5f, 0.47f, 0.42f, 0.6f));
        main.maxParticles = 300;

        EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        ShapeModule shape = ps.shape;
        shape.enabled = false;
        Velocity(ps, 1.2f, 1.6f, 0.3f);
        Grow(ps, 0.35f);
        Fade(ps, 0.04f, 0.4f, 0.6f);
        return ps;
    }

    // Smoke from a few ruins in the map, the same on both banks (mirrored),
    // and from four fires far off the map.
    private static int BuildSmokeColumns(Transform root, Material material)
    {
        var group = new GameObject("Smoke Columns").transform;
        group.SetParent(root, false);
        List<Bounds> ruins = Ruins();
        var north = ruins.Where(b => b.center.z > 5f).ToList();
        var south = ruins.Where(b => b.center.z < -5f).ToList();
        var random = new System.Random(1918);
        var picked = new List<Bounds>();

        while (picked.Count < 3 && north.Count > 0)
        {
            Bounds next = picked.Count == 0
                ? north[random.Next(north.Count)]
                : north.OrderByDescending(b => picked.Min(p => Vector3.Distance(p.center, b.center))).First();
            picked.Add(next);
            north.Remove(next);
        }

        int count = 0;

        foreach (Bounds ruin in picked)
        {
            Column(group, Top(ruin), 1f, ref count);
            Vector3 mirrored = new Vector3(ruin.center.x, 0f, -ruin.center.z);
            Bounds partner = south.OrderBy(b => Vector3.Distance(b.center, mirrored)).FirstOrDefault();
            bool close = south.Count > 0 && Vector3.Distance(partner.center, mirrored) < 12f;
            Column(group, close ? Top(partner) : Ground(mirrored) + Vector3.up * 2f, 1f, ref count);
        }

        foreach (Vector2 far in new[] { new Vector2(-150f, 70f), new Vector2(250f, -60f), new Vector2(-110f, -330f), new Vector2(205f, 320f) })
        {
            Column(group, Ground(new Vector3(far.x, 0f, far.y)), 2.6f, ref count);
        }

        return count;

        void Column(Transform parent, Vector3 at, float scale, ref int n)
        {
            n++;
            ParticleSystem ps = NewSystem(parent, scale > 1f ? "Distant Smoke " + n : "Smoke " + n, at, material);
            MainModule main = ps.main;
            main.prewarm = true;
            main.startLifetime = new MinMaxCurve(22f, 30f);
            main.startSpeed = new MinMaxCurve(1.2f * scale, 2f * scale);
            main.startSize = new MinMaxCurve(4f * scale, 7f * scale);
            main.startRotation = new MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new MinMaxGradient(new Color(0.2f, 0.19f, 0.18f, 0.55f), new Color(0.34f, 0.33f, 0.31f, 0.45f));
            main.maxParticles = 150;

            EmissionModule emission = ps.emission;
            emission.rateOverTime = 5f;
            ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.8f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Velocity(ps, 1.3f * scale, 0f, 0.3f * scale);
            Grow(ps, 0.3f);
            Fade(ps, 0.08f, 0.6f, 0.7f);
            RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new MinMaxCurve(-0.2f, 0.2f);
        }
    }

    // Low mist lying in no man's land and the canal bed, the same each side.
    private static int BuildMist(Transform root, Material material)
    {
        var group = new GameObject("Ground Mist").transform;
        group.SetParent(root, false);
        var spots = new List<Vector3>();

        foreach (float x in new[] { -30f, 0f, 100f, 128f })
        {
            spots.Add(new Vector3(x, 0f, 40f));
            spots.Add(new Vector3(x, 0f, -40f));
        }

        // The wide no man's land between the village and the wire.
        foreach (float x in new[] { -20f, 20f, 70f, 110f })
        {
            spots.Add(new Vector3(x, 0f, 85f));
            spots.Add(new Vector3(x, 0f, -85f));
            spots.Add(new Vector3(x + 12f, 0f, 118f));
            spots.Add(new Vector3(x + 12f, 0f, -118f));
        }

        spots.Add(new Vector3(46f, 0f, 54f));
        spots.Add(new Vector3(46f, 0f, -54f));
        spots.Add(new Vector3(30f, 0f, 0f));
        spots.Add(new Vector3(70f, 0f, 0f));

        for (int i = 0; i < spots.Count; i++)
        {
            ParticleSystem ps = NewSystem(group, "Mist " + (i + 1), Ground(spots[i]) + Vector3.up * 0.6f, material);
            MainModule main = ps.main;
            main.prewarm = true;
            main.startLifetime = new MinMaxCurve(18f, 26f);
            main.startSpeed = new MinMaxCurve(0.05f, 0.2f);
            main.startSize = new MinMaxCurve(10f, 16f);
            main.startRotation = new MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new MinMaxGradient(new Color(0.8f, 0.79f, 0.75f, 0.07f), new Color(0.86f, 0.85f, 0.81f, 0.1f));
            main.maxParticles = 70;

            EmissionModule emission = ps.emission;
            emission.rateOverTime = 2.8f;
            ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 0.8f, 22f);
            Velocity(ps, 0.35f, 0f, 0.1f);
            Fade(ps, 0.2f, 0.7f, 1f);
            SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new MinMaxCurve(1.2f, AnimationCurve.Linear(0f, 0.8f, 1f, 1f));
        }

        return spots.Count;
    }

    private static int BuildBalloons(Transform root)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BalloonPath);

        if (prefab == null)
        {
            return 0;
        }

        var group = new GameObject("Barrage Balloons").transform;
        group.SetParent(root, false);
        var random = new System.Random(1917);
        var spots = new[] { new Vector2(-40f, 330f), new Vector2(150f, 318f), new Vector2(-10f, -325f), new Vector2(125f, -335f) };

        foreach (Vector2 spot in spots)
        {
            var balloon = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            balloon.transform.position = Ground(new Vector3(spot.x, 0f, spot.y));
            balloon.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            balloon.transform.localScale = Vector3.one * 1.6f;

            foreach (Collider collider in balloon.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(collider);
            }

            balloon.AddComponent<BalloonDrift>();
        }

        return spots.Length;
    }

    private static int BuildCrows(Transform root, Material material)
    {
        var group = new GameObject("Crows").transform;
        group.SetParent(root, false);
        var spots = new[] { new Vector3(-22f, 16f, 25f), new Vector3(-30f, 19f, -38f), new Vector3(103f, 14f, 34f), new Vector3(103f, 15f, -34f),
            new Vector3(-25f, 18f, 100f), new Vector3(-18f, 17f, -105f) };

        for (int i = 0; i < spots.Length; i++)
        {
            var go = new GameObject("Crow Flock " + (i + 1));
            go.transform.SetParent(group, false);
            go.transform.position = Ground(new Vector3(spots[i].x, 0f, spots[i].z));
            CrowFlock flock = go.AddComponent<CrowFlock>();
            flock.crowMaterial = material;
            flock.count = 5 + i % 3;
            flock.height = spots[i].y;
        }

        return spots.Length;
    }

    // ---------------------------------------------------------------- helpers

    private static List<Bounds> Ruins()
    {
        var list = new List<Bounds>();
        GameObject map = GameObject.Find(MapRootName);

        if (map == null)
        {
            return list;
        }

        foreach (Transform t in map.GetComponentsInChildren<Transform>())
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) || !t.gameObject.activeInHierarchy)
            {
                continue;
            }

            string name = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)?.name ?? t.name;
            bool ruin = name.StartsWith("Bld_House_Destroyed_0") || name.StartsWith("Bld_Destroyed_House")
                || (name.StartsWith("Veh_") && name.Contains("Destroyed"));

            if (!ruin || Mathf.Abs(t.position.x - CenterX) > 95f || Mathf.Abs(t.position.z) > 125f)
            {
                continue;
            }

            Renderer[] renderers = t.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
            {
                continue;
            }

            Bounds bounds = renderers[0].bounds;

            foreach (Renderer r in renderers)
            {
                bounds.Encapsulate(r.bounds);
            }

            list.Add(bounds);
        }

        return list;
    }

    private static Vector3 Top(Bounds bounds)
    {
        return new Vector3(bounds.center.x, bounds.max.y - 0.5f, bounds.center.z);
    }

    private static Vector3 Ground(Vector3 point)
    {
        point.y = terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : 1f;
        return point;
    }

    private static ParticleSystem NewSystem(Transform parent, string name, Vector3 position, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        MainModule main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.gravityModifier = 0f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return ps;
    }

    private static void Velocity(ParticleSystem ps, float x, float y, float z)
    {
        VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new MinMaxCurve(x);
        velocity.y = new MinMaxCurve(y);
        velocity.z = new MinMaxCurve(z);
    }

    // The pack's ash texture is a 3x3 sprite sheet: a frame per particle,
    // picked at random and held (two constants = random between them). Its
    // smoke sheet is clusters of dots, which read as specks at range, so
    // smoke and mist use PuffTexture instead.
    private static void Sheet(ParticleSystem ps, int tiles, MinMaxCurve frame)
    {
        TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = tiles;
        sheet.numTilesY = tiles;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = frame;
    }

    // A soft, lumpy puff for smoke, mist and shell bursts (white: the
    // particle colour tints it). Written once as a PNG; after that it is the
    // user's to repaint.
    internal static Texture2D PuffTexture()
    {
        string path = Folder + "/SmokePuff.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        if (existing != null)
        {
            return existing;
        }

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float n = 0.5f * Mathf.PerlinNoise(13.1f + u * 2.2f, 7.7f + v * 2.2f)
                    + 0.3f * Mathf.PerlinNoise(31.3f + u * 4.7f, 19.9f + v * 4.7f)
                    + 0.2f * Mathf.PerlinNoise(53.5f + u * 9.3f, 41.1f + v * 9.3f);
                float r = Mathf.Sqrt(u * u + v * v) + (n - 0.5f) * 0.4f;
                float edge = 1f - Mathf.SmoothStep(0.3f, 0.95f, r);
                float alpha = Mathf.Clamp01(edge * (0.7f + 0.4f * n));
                float shade = Mathf.Lerp(0.8f, 1f, n);
                texture.SetPixel(x, y, new Color(shade, shade, shade, alpha));
            }
        }

        File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void Grow(ParticleSystem ps, float startShare)
    {
        SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, startShare, 1f, 1f));
    }

    // Alpha over life: in by fadeIn, holding to holdUntil (dropping to
    // holdAlpha), out by the end.
    private static void Fade(ParticleSystem ps, float fadeIn, float holdUntil, float holdAlpha)
    {
        ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(holdAlpha, holdUntil), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;
    }

    // URP Particles/Unlit, alpha blended, with soft edges against geometry
    // (softFar, 0 = off) and fading out near the camera.
    internal static Material ParticleMaterial(string name, Texture texture, float softFar, float cameraNear, float cameraFar)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material material = LoadOrCreate(name, shader);
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        bool soft = softFar > 0f;
        material.SetFloat("_SoftParticlesEnabled", soft ? 1f : 0f);
        material.SetFloat("_SoftParticlesNearFadeDistance", 0f);
        material.SetFloat("_SoftParticlesFarFadeDistance", Mathf.Max(0.01f, softFar));
        material.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / Mathf.Max(0.01f, softFar), 0f, 0f));
        SetKeyword(material, "_SOFTPARTICLES_ON", soft);

        material.SetFloat("_CameraFadingEnabled", 1f);
        material.SetFloat("_CameraNearFadeDistance", cameraNear);
        material.SetFloat("_CameraFarFadeDistance", cameraFar);
        material.SetVector("_CameraFadeParams", new Vector4(cameraNear, 1f / Mathf.Max(0.01f, cameraFar - cameraNear), 0f, 0f));
        SetKeyword(material, "_FADING_ON", true);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CrowMaterial()
    {
        Material material = LoadOrCreate("Crow", Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", new Color(0.04f, 0.04f, 0.045f));
        material.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // Created once; after that its look is the user's.
    private static Material CloudMaterial()
    {
        string path = Folder + "/CloudLayer.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(Shader.Find("Wire and Warfare/Cloud Layer"));
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static Material LoadOrCreate(string name, Shader shader)
    {
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = shader;
        return material;
    }

    private static void SetKeyword(Material material, string keyword, bool on)
    {
        if (on)
        {
            material.EnableKeyword(keyword);
        }
        else
        {
            material.DisableKeyword(keyword);
        }
    }

    // A sphere the cloud shader turns into directions round the camera; its
    // bounds are huge so it is never culled. Updated in place.
    private static Mesh DomeMesh()
    {
        string path = Folder + "/SkyDome.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);

        if (mesh == null)
        {
            mesh = new Mesh { name = "SkyDome" };
            AssetDatabase.CreateAsset(mesh, path);
        }

        const int rings = 16;
        const int segments = 32;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        for (int r = 0; r <= rings; r++)
        {
            float pitch = Mathf.PI * r / rings - Mathf.PI * 0.5f;

            for (int s = 0; s <= segments; s++)
            {
                float yaw = Mathf.PI * 2f * s / segments;
                vertices.Add(new Vector3(Mathf.Cos(pitch) * Mathf.Cos(yaw), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Sin(yaw)));
            }
        }

        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = r * (segments + 1) + s;
                int b = a + segments + 1;
                triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ---------------------------------------------------------------- pictures

    private static void Shots()
    {
        GameObject root = GameObject.Find(RootName);

        if (root == null || terrain == null)
        {
            return;
        }

        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>())
        {
            if (ps.emission.rateOverTime.constant > 0f)
            {
                ps.Simulate(40f, false, true, false);
            }
        }

        string folder = Path.GetFullPath("Builds/ambience-shots");
        Directory.CreateDirectory(folder);
        Vector3 Eye(float x, float z) => Ground(new Vector3(x, 0f, z)) + Vector3.up * 1.65f;

        Shoot(folder, "1-allied-front-south", Eye(25.5f, 144f), Quaternion.Euler(2f, 180f, 0f));
        Shoot(folder, "2-bridge-north-balloon", Eye(46f, 24f), Quaternion.Euler(-6f, 345f, 0f));
        Shoot(folder, "3-village-sky", Eye(40f, -30f), Quaternion.Euler(-22f, 200f, 0f));
        Shoot(folder, "4-central-front-north", Eye(30f, -144f), Quaternion.Euler(2f, 0f, 0f));
    }

    private static void Shoot(string folder, string name, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("AmbienceShotCamera");
        Camera cam = go.AddComponent<Camera>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        go.transform.SetPositionAndRotation(position, rotation);
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 1000f;

        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());

        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
