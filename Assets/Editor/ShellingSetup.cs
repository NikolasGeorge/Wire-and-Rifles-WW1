using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.ParticleSystem;

// Tools > Wire and Warfare > Set Up Shelling: makes Resources/ShellBarrage.prefab
// (ShellBarrage: its particles and the sounds in Assets/Audio/Shelling). Fire,
// earth and smoke use the flipbooks of Unity's Particle Pack (without the pack:
// plain soft puffs). Also Resources/StrikeSignal.prefab, the flare and coloured
// smoke on an Officer's mark, and the smoke grenade's cloud
// (GrenadeVisuals.smokeFx). A prefab that is there is left as tuned; delete it
// to have it made again.
// Batch: ShellingSetup.RunFromCommandLine, which also renders
// Builds/effect-shots/shelling-*.png.
public static class ShellingSetup
{
    private const string PrefabPath = "Assets/Resources/ShellBarrage.prefab";
    private const string SignalPath = "Assets/Resources/StrikeSignal.prefab";
    private const string CloudFolder = "Assets/Prefabs/Effects";
    private const string CloudPath = CloudFolder + "/SmokeGrenadeCloud.prefab";
    private const string Sounds = "Assets/Audio/Shelling/";
    private const string Pack = "Assets/UnityTechnologies/ParticlePack/EffectExamples/Fire & Explosion Effects/Prefabs/";

    [MenuItem("Tools/Wire and Warfare/Set Up Shelling")]
    public static void SetUp()
    {
        SetUpSignal();
        SetUpGrenadeSmoke();

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Debug.Log("[Shelling] " + PrefabPath + " is there; delete it to have it made again.");
            SetUpStrikeKinds();
            SetUpFlyingShells();
            return;
        }

        Material smoke = AmbienceSetup.ParticleMaterial("ShellSmoke", AmbienceSetup.PuffTexture(), 1.5f, 1f, 4f);
        Material fire = AmbienceSetup.ParticleMaterial("ShellFire", AmbienceSetup.PuffTexture(), 1f, 1f, 4f);
        fire.SetFloat("_Blend", 2f); // additive
        fire.SetFloat("_DstBlend", (float)BlendMode.One);
        EditorUtility.SetDirty(fire);

        var root = new GameObject("ShellBarrage");
        ShellBarrage barrage = root.AddComponent<ShellBarrage>();
        barrage.incoming = new[] { Clip("ShellIncoming1"), Clip("ShellIncoming2"), Clip("ShellIncoming3") };
        barrage.incomingLands = new[] { 1.45f, 1.6f, 1.4f };
        barrage.burst = Clip("ShellBurst");
        barrage.burstFar = Clip("ShellBurstFar");
        Transform Group(string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(root.transform, false);
            return group;
        }

        Transform howitzer = Group("Howitzer"), heavy = Group("Heavy"), mortar = Group("Mortar"), black = Group("Black Smoke"), shrapnel = Group("Shrapnel");
        var soot = new MinMaxGradient(new Color(0.07f, 0.065f, 0.06f, 1f), new Color(0.16f, 0.15f, 0.14f, 0.95f));
        var pale = new MinMaxGradient(new Color(0.86f, 0.84f, 0.8f, 0.95f), new Color(0.66f, 0.64f, 0.61f, 0.9f));

        barrage.kinds = new[]
        {
            // The ordinary shell: fire, a column of earth, dark smoke.
            new ShellBarrage.Kind
            {
                name = "Howitzer", weight = 5f, pitch = 0.98f, strength = 1f, layers = new[]
                {
                    Of(Flash(howitzer, fire), 2),
                    Of(Fire(howitzer, fire), 4),
                    Of(Smoke(howitzer, smoke), 7),
                    Of(Dust(howitzer, smoke), 14),
                    Of(Earth(howitzer, "Column", smoke, 7f, new Vector2(9f, 27f), new Vector2(3.4f, 6.5f)), 24),
                    Of(Earth(howitzer, "Spray", smoke, 24f, new Vector2(8f, 20f), new Vector2(2f, 4f)), 18),
                    Of(Clods(howitzer), 26)
                }
            },
            // One of the big ones: half as large again, slow and deep.
            new ShellBarrage.Kind
            {
                name = "Heavy", weight = 1.5f, pitch = 0.76f, strength = 1.35f, layers = new[]
                {
                    Of(Sized(Flash(heavy, fire), 1.5f), 2),
                    Of(Sized(Fire(heavy, fire), 1.15f), 4),
                    Of(Sized(Smoke(heavy, smoke), 1.45f), 8),
                    Of(Sized(Dust(heavy, smoke), 1.5f), 18),
                    Of(Sized(Earth(heavy, "Column", smoke, 9f, new Vector2(9f, 27f), new Vector2(3.4f, 6.5f)), 1.5f), 30),
                    Of(Sized(Earth(heavy, "Spray", smoke, 28f, new Vector2(8f, 20f), new Vector2(2f, 4f)), 1.4f), 22),
                    Of(Sized(Clods(heavy), 1.35f), 38)
                }
            },
            // A trench mortar: a wide low spray of mud, hardly any fire.
            new ShellBarrage.Kind
            {
                name = "Mortar", weight = 3f, pitch = 1.2f, strength = 0.7f, layers = new[]
                {
                    Of(Sized(Flash(mortar, fire), 0.55f), 1),
                    Of(Sized(Fire(mortar, fire), 0.5f), 2),
                    Of(Sized(Smoke(mortar, smoke), 0.55f), 3),
                    Of(Sized(Dust(mortar, smoke), 0.9f), 14),
                    Of(Sized(Earth(mortar, "Spray", smoke, 36f, new Vector2(7f, 21f), new Vector2(2.4f, 4.6f)), 0.85f), 34),
                    Of(Sized(Clods(mortar), 0.85f), 22)
                }
            },
            // A "coal box": less earth, a tower of black smoke.
            new ShellBarrage.Kind
            {
                name = "Black smoke", weight = 2f, pitch = 0.88f, strength = 1.1f, layers = new[]
                {
                    Of(Flash(black, fire), 2),
                    Of(Sized(Fire(black, fire), 0.6f), 3),
                    Of(Tinted(Sized(Smoke(black, smoke), 1.5f), soot), 18),
                    Of(Dust(black, smoke), 10),
                    Of(Tinted(Sized(Earth(black, "Column", smoke, 9f, new Vector2(6f, 24f), new Vector2(3f, 6f)), 1.2f), soot), 26),
                    Of(Clods(black), 14)
                }
            },
            // Shrapnel: a flash and a pale puff overhead, the ground below
            // kicked up by the balls.
            new ShellBarrage.Kind
            {
                name = "Shrapnel", weight = 2.5f, height = 15f, pitch = 1.35f, strength = 0.8f, layers = new[]
                {
                    Of(Sized(Flash(shrapnel, fire), 0.6f), 2),
                    Of(Sized(Fire(shrapnel, fire), 0.45f), 2),
                    Of(Puff(shrapnel, smoke, pale), 16),
                    Of(Kicks(shrapnel, smoke), 24, true)
                }
            }
        };

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[Shelling] Made " + PrefabPath);
        SetUpStrikeKinds();
        SetUpFlyingShells();
    }

    // The Officer's smoke, gas and flare shells: a small charge that throws up
    // little earth (the mortar's) or a puff in the air (the shrapnel's), never
    // used by the shelling itself (weight 0). And what they leave behind. What
    // is there is kept.
    private static void SetUpStrikeKinds()
    {
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>();
        ShellBarrage.Kind Of(string name) => System.Array.Find(barrage.kinds, kind => kind.name == name);
        ShellBarrage.Layer Some(string kind, string system, int count)
        {
            ShellBarrage.Layer from = System.Array.Find(Of(kind).layers, layer => layer.system != null && layer.system.name == system);
            return new ShellBarrage.Layer { system = from.system, count = count };
        }

        void Add(string name, float pitch, float strength, params ShellBarrage.Layer[] layers)
        {
            if (Of(name) != null) return;

            ArrayUtility.Add(ref barrage.kinds, new ShellBarrage.Kind { name = name, weight = 0f, pitch = pitch, strength = strength, dull = true, layers = layers });
            Debug.Log("[Shelling] New kind of shell: " + name);
        }

        Add("Smoke shell", 1.25f, 0.25f, Some("Mortar", "Dust", 6), Some("Mortar", "Clods", 9));
        Add("Gas shell", 1.4f, 0.25f, Some("Mortar", "Dust", 6), Some("Mortar", "Clods", 9));
        Add("Flare shell", 1.8f, 0f, Some("Shrapnel", "Puff", 4));

        if (barrage.smokeShellCloud == null) barrage.smokeShellCloud = SmokeShellCloud();
        if (barrage.gasCloud == null) barrage.gasCloud = GasCloudPrefab();

        EditorUtility.SetDirty(barrage);
        PrefabUtility.SavePrefabAsset(barrage.gameObject);
    }

    // SmokeRules.Shell: 9 m round, up in 2.4 s, thinning from 24 s, gone by 30.
    // The grenade's cloud in fewer and bigger puffs: 16 may stand at once.
    private static GameObject SmokeShellCloud()
    {
        const string path = CloudFolder + "/SmokeShellCloud.prefab";
        GameObject cloud = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (cloud != null) return cloud;

        Material smoke = PuffMaterial();
        Mesh puff = PuffMesh();
        var root = new GameObject("SmokeShellCloud");

        void Part(string name, uint seed, int count, Vector2 speed, Vector2 size, float darkest, bool flat)
        {
            ParticleSystem ps = CloudPart(root.transform, name, smoke, puff, seed, count);
            MainModule main = ps.main;
            main.startLifetime = new MinMaxCurve(26.5f, 31f);
            main.startSpeed = new MinMaxCurve(speed.x, speed.y);
            main.startSize = new MinMaxCurve(size.x, size.y);
            main.startColor = new MinMaxGradient(Color.white, new Color(darkest, darkest, darkest));
            Point(ps, 0.4f);

            if (flat)
            {
                ps.transform.localPosition = Vector3.up * 1.1f;
                ShapeModule ring = ps.shape;
                ring.shapeType = ParticleSystemShapeType.Circle;
            }

            ps.emission.SetBursts(new[] { new Burst(0f, count / 2), new Burst(0.3f, count - count / 2) });
        }

        // 1.4 m out for every metre a second (CloudPart, over this long a life).
        Part("Cloud", 21, 26, new Vector2(0.6f, 4.2f), new Vector2(3.8f, 5.8f), 0.93f, false);
        Part("Crust", 22, 46, new Vector2(4.6f, 5.4f), new Vector2(2.2f, 3.9f), 0.94f, false);
        Part("Skirt", 23, 14, new Vector2(4.4f, 5.1f), new Vector2(3.6f, 4.8f), 0.88f, true);

        cloud = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[Shelling] Made " + path);
        return cloud;
    }

    private static GasCloud GasCloudPrefab()
    {
        const string path = CloudFolder + "/GasCloud.prefab";
        const string materialPath = "Assets/Data/Ambience/GasCloud.mat";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made.GetComponent<GasCloud>();

        Material gas = AssetDatabase.LoadAssetAtPath<Material>(materialPath);

        if (gas == null)
        {
            gas = new Material(Shader.Find("Wire and Warfare/Smoke Puff"));
            gas.SetColor("_LightColor", new Color(0.74f, 0.73f, 0.33f));
            gas.SetColor("_ShadeColor", new Color(0.5f, 0.52f, 0.2f));
            gas.SetColor("_InsideColor", new Color(0.62f, 0.63f, 0.28f));
            gas.SetFloat("_Opacity", 0.5f);
            AssetDatabase.CreateAsset(gas, materialPath);
        }

        var root = new GameObject("GasCloud");
        ParticleSystem ps = NewSystem(root.transform, "Puffs", gas, 600);
        MainModule main = ps.main;
        main.startSize3D = true;
        main.startRotation3D = true;
        main.startSpeed = 0f;
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = PuffMesh();
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sortMode = ParticleSystemSortMode.None;
        RotationOverLifetimeModule turn = ps.rotationOverLifetime;
        turn.enabled = true;
        turn.separateAxes = true;
        turn.x = turn.z = new MinMaxCurve(0f, 0f);
        turn.y = new MinMaxCurve(-0.06f, 0.06f);
        Swell(ps, 0.08f, 0.82f);
        root.AddComponent<GasCloud>().puffs = ps;
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[Shelling] Made " + path);
        return made.GetComponent<GasCloud>();
    }

    // The shells the Officer's strikes show coming down: the pack's rounds. A
    // kind that has its model keeps it.
    private static void SetUpFlyingShells()
    {
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>();

        foreach (ShellBarrage.Kind kind in barrage.kinds)
        {
            if (kind.model != null) continue;

            switch (kind.name)
            {
                case "Howitzer":
                case "Smoke shell":
                case "Gas shell":
                case "Black smoke": kind.model = FlyingShell("Prop_Shell_02", 1.3f); break;
                case "Heavy": kind.model = FlyingShell("Prop_Shell_01", 1.6f); break;
                case "Flare shell":
                case "Mortar": kind.model = FlyingShell("Prop_Shell_03", 0.9f); break;
                default: continue;
            }

            EditorUtility.SetDirty(barrage);
            Debug.Log("[Shelling] " + kind.name + " flies as " + kind.model.name);
        }

        PrefabUtility.SavePrefabAsset(barrage.gameObject);
    }

    // The pack's rounds stand upright in their brass cases, which stay in the
    // gun: the same shape in plain steel, with the rim left as the copper band. Nose along z, its middle on the pivot, `length` metres (more
    // than life size, to be seen).
    private static GameObject FlyingShell(string prop, float length)
    {
        const string folder = CloudFolder + "/Shells";
        string path = folder + "/" + prop.Replace("Prop_", "") + "_Flying.prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);

        if (made != null)
        {
            return made;
        }

        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder(CloudFolder, "Shells");
        }

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stylized World War 1 - Western front/Prefabs/Props/" + prop + ".prefab");
        MeshRenderer renderer = source.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers[0] as MeshRenderer;
        Mesh round = renderer.GetComponent<MeshFilter>().sharedMesh;
        Matrix4x4 upright = source.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        Vector3[] from = System.Array.ConvertAll(round.vertices, upright.MultiplyPoint3x4);
        Vector3[] fromNormals = System.Array.ConvertAll(round.normals, normal => upright.MultiplyVector(normal).normalized);
        Vector2[] fromUv = round.uv;
        int[] corners = round.triangles;
        float low = float.MaxValue, high = float.MinValue;

        foreach (Vector3 point in from)
        {
            low = Mathf.Min(low, point.y);
            high = Mathf.Max(high, point.y);
        }

        var vertices = new Vector3[corners.Length];
        var normals = new Vector3[corners.Length];
        var uv = new Vector2[corners.Length];
        var steel = new System.Collections.Generic.List<int>();
        var band = new System.Collections.Generic.List<int>();
        float scale = length / (high - low);
        Quaternion lay = Quaternion.Euler(90f, 0f, 0f); // up to forward

        for (int i = 0; i < corners.Length; i++)
        {
            int first = i - i % 3;
            bool rim = Mathf.Max(from[corners[first]].y, from[corners[first + 1]].y, from[corners[first + 2]].y) < Mathf.Lerp(low, high, 0.1f);
            vertices[i] = lay * (from[corners[i]] - Vector3.up * (low + high) * 0.5f) * scale;
            normals[i] = lay * fromNormals[corners[i]];
            uv[i] = fromUv[corners[i]];
            (rim ? band : steel).Add(i);
        }

        var mesh = new Mesh { name = prop.Replace("Prop_", "") + "_Flying", vertices = vertices, normals = normals, uv = uv, subMeshCount = 2 };
        mesh.SetTriangles(steel, 0);
        mesh.SetTriangles(band, 1);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Path.ChangeExtension(path, ".asset"));

        var go = new GameObject(mesh.name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer look = go.AddComponent<MeshRenderer>();
        look.sharedMaterials = new[] { ShellSteel(folder), renderer.sharedMaterial };
        look.shadowCastingMode = ShadowCastingMode.Off;
        made = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return made;
    }

    private static Material ShellSteel(string folder)
    {
        string path = folder + "/ShellSteel.mat";
        Material steel = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (steel == null)
        {
            steel = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            steel.SetColor("_BaseColor", new Color(0.27f, 0.285f, 0.28f));
            steel.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(steel, path);
        }

        return steel;
    }

    private static void SetUpSignal()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SignalPath) != null)
        {
            Debug.Log("[Shelling] " + SignalPath + " is there; delete it to have it made again.");
            return;
        }

        var root = new GameObject("StrikeSignal");
        StrikeSignal signal = root.AddComponent<StrikeSignal>();
        Material puff = AmbienceSetup.ParticleMaterial("ShellSmoke", AmbienceSetup.PuffTexture(), 1.5f, 1f, 4f);
        signal.smoke = SignalSmoke(root.transform, puff);
        signal.flare = SignalFlare(root.transform, AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Ambience/ShellFire.mat"));

        signal.glow = new GameObject("Glow").AddComponent<Light>();
        signal.glow.transform.SetParent(root.transform, false);
        signal.glow.transform.localPosition = Vector3.up * 1.2f;
        signal.glow.type = LightType.Point;
        signal.glow.range = 22f;
        signal.glow.intensity = 30f;
        signal.glow.shadows = LightShadows.None;

        PrefabUtility.SaveAsPrefabAsset(root, SignalPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[Shelling] Made " + SignalPath);
    }

    // Thin and tall, up at once: the shells may be only five seconds off.
    private static ParticleSystem SignalSmoke(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Smoke", material, 160);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(4.5f, 7f);
        main.startSpeed = new MinMaxCurve(6f, 9f);
        main.startSize = new MinMaxCurve(1.1f, 1.8f);
        Cone(ps, 3f, 0.15f);

        EmissionModule emission = ps.emission;
        emission.rateOverTime = 16f;

        LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 2.2f;
        drag.dampen = 0.025f;

        ForceOverLifetimeModule wind = ps.forceOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = 0.45f;
        wind.z = 0.12f;
        Grow(ps, 0.6f, 3.2f);
        Fade(ps, 0.03f, 0.45f);
        return ps;
    }

    private static ParticleSystem SignalFlare(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Flare", material, 60);
        ps.transform.localPosition = Vector3.up * 0.35f;
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(0.08f, 0.18f);
        main.startSpeed = 0f;
        main.startSize = new MinMaxCurve(1.6f, 3.4f);
        Point(ps, 0.05f);

        EmissionModule emission = ps.emission;
        emission.rateOverTime = 40f;
        Fade(ps, 0f, 0.4f);
        return ps;
    }

    // The cloud of SmokeRules, which the garrison goes by: 4.5 m round, up in
    // 1.2 s, thinning from 10 s, gone soon after 12. Fixed seeds, so it is
    // the same on every screen. Low-poly puffs, like the rest of the game (the
    // user found soft smoke sprites too realistic): they grow and shrink
    // instead of fading. The shader makes the whole cloud a little see-through.
    private static void SetUpGrenadeSmoke()
    {
        GrenadeVisuals visuals = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>("Assets/Resources/GrenadeVisuals.asset");
        GameObject cloud = AssetDatabase.LoadAssetAtPath<GameObject>(CloudPath);

        if (cloud == null)
        {
            Material smoke = PuffMaterial();
            Mesh puff = PuffMesh();
            var root = new GameObject("SmokeGrenadeCloud");

            ParticleSystem body = CloudPart(root.transform, "Cloud", smoke, puff, 11, 60);
            MainModule main = body.main;
            main.startLifetime = new MinMaxCurve(11f, 13.2f);
            main.startSpeed = new MinMaxCurve(1.4f, 5.2f);
            main.startSize = new MinMaxCurve(1.7f, 2.9f);
            main.startColor = new MinMaxGradient(Color.white, new Color(0.93f, 0.93f, 0.93f));
            Point(body, 0.25f);
            body.emission.SetBursts(new[] { new Burst(0f, 12), new Burst(0.12f, 8, 6, 0.14f) });

            // The outside of it, knobbly.
            ParticleSystem crust = CloudPart(root.transform, "Crust", smoke, puff, 15, 90);
            main = crust.main;
            main.startLifetime = new MinMaxCurve(10.4f, 13f);
            main.startSpeed = new MinMaxCurve(5f, 6.2f);
            main.startSize = new MinMaxCurve(0.9f, 1.9f);
            main.startColor = new MinMaxGradient(Color.white, new Color(0.94f, 0.94f, 0.94f));
            Point(crust, 0.25f);
            crust.emission.SetBursts(new[] { new Burst(0.05f, 15, 6, 0.12f) });

            // Wider along the ground, and a little darker.
            ParticleSystem skirt = CloudPart(root.transform, "Skirt", smoke, puff, 12, 16);
            skirt.transform.localPosition = Vector3.up * 0.5f;
            main = skirt.main;
            main.startLifetime = new MinMaxCurve(10.6f, 12.6f);
            main.startSpeed = new MinMaxCurve(4.8f, 6f);
            main.startSize = new MinMaxCurve(1.7f, 2.5f);
            main.startColor = new MinMaxGradient(new Color(0.95f, 0.95f, 0.95f), new Color(0.88f, 0.88f, 0.88f));
            ShapeModule ring = skirt.shape;
            ring.enabled = true;
            ring.shapeType = ParticleSystemShapeType.Circle;
            ring.radius = 0.2f;
            skirt.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            skirt.emission.SetBursts(new[] { new Burst(0.05f, 16) });

            // Small ones bubbling off the outside, so it is never still.
            ParticleSystem loose = CloudPart(root.transform, "Loose", smoke, puff, 13, 40);
            main = loose.main;
            main.duration = 9.5f;
            main.startDelay = 0.7f;
            main.startLifetime = new MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = 0f;
            main.startSize = new MinMaxCurve(0.7f, 1.4f);
            main.startColor = new MinMaxGradient(Color.white, new Color(0.94f, 0.94f, 0.94f));
            Point(loose, 3.6f);
            ShapeModule outside = loose.shape;
            outside.radiusThickness = 0.15f;
            EmissionModule emission = loose.emission;
            emission.rateOverTime = 12f;
            VelocityOverLifetimeModule drift = loose.velocityOverLifetime;
            drift.speedModifier = 1f;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = 0.25f;
            drift.y = 0.3f;
            drift.z = 0.08f;
            Swell(loose, 0.35f, 0.5f);

            // Spat out of the canister, seen before the cloud covers it.
            ParticleSystem jet = CloudPart(root.transform, "Jet", smoke, puff, 14, 30);
            main = jet.main;
            main.duration = 1.6f;
            main.startLifetime = new MinMaxCurve(0.4f, 0.7f);
            main.startSpeed = new MinMaxCurve(3.5f, 6f);
            main.startSize = new MinMaxCurve(0.35f, 0.75f);
            Cone(jet, 28f, 0.04f);
            emission = jet.emission;
            emission.rateOverTime = 26f;
            VelocityOverLifetimeModule flight = jet.velocityOverLifetime;
            flight.enabled = false;
            Swell(jet, 0.4f, 0.55f);

            Directory.CreateDirectory(CloudFolder);
            AssetDatabase.ImportAsset(CloudFolder);
            cloud = PrefabUtility.SaveAsPrefabAsset(root, CloudPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Shelling] Made " + CloudPath);
        }
        else
        {
            Debug.Log("[Shelling] " + CloudPath + " is there; delete it to have it made again.");
        }

        if (visuals != null && visuals.smokeFx == null)
        {
            visuals.smokeFx = cloud;
            EditorUtility.SetDirty(visuals);
        }

        AssetDatabase.SaveAssets();
    }

    // One go of puffs that fly out, stop where they are and hang there,
    // slowly turning over.
    private static ParticleSystem CloudPart(Transform root, string name, Material material, Mesh puff, uint seed, int most)
    {
        ParticleSystem ps = NewSystem(root, name, material, most);
        ps.useAutoRandomSeed = false;
        ps.randomSeed = seed;
        MainModule main = ps.main;
        main.loop = false;
        main.duration = 2f;
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = puff;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sortMode = ParticleSystemSortMode.None;

        // Slowing to a stop in the first tenth of its life: 0.6 m out for
        // every metre a second it starts with.
        VelocityOverLifetimeModule speed = ps.velocityOverLifetime;
        speed.enabled = true;
        speed.speedModifier = new MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, -10f), new Keyframe(0.1f, 0f, -10f, 0f), new Keyframe(1f, 0f, 0f, 0f)));

        RotationOverLifetimeModule turn = ps.rotationOverLifetime;
        turn.enabled = true;
        turn.separateAxes = true;
        turn.x = turn.y = turn.z = new MinMaxCurve(-0.2f, 0.2f);
        Swell(ps, 0.09f, 0.82f);
        return ps;
    }

    // Up to full size by `full` of its life, held until `hold`, then down to
    // nothing.
    private static void Swell(ParticleSystem ps, float full, float hold)
    {
        SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.1f, 0f, 1.6f / full),
            new Keyframe(full, 0.93f, 0.4f, 0.4f), new Keyframe(hold, 1f, 0f, 0f), new Keyframe(1f, 0f, -2f / (1f - hold), 0f)));
    }

    // Shaders/SmokePuff: its two tones are set on the material.
    private static Material PuffMaterial()
    {
        const string path = "Assets/Data/Ambience/GrenadeSmoke.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(Shader.Find("Wire and Warfare/Smoke Puff"));
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    // A lumpy ball of 80 faces, a metre across, their edges half rounded off
    // in the shading.
    private static Mesh PuffMesh()
    {
        const string path = "Assets/Data/Ambience/SmokePuffMesh.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);

        if (mesh != null)
        {
            return mesh;
        }

        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] v =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        var corners = new System.Collections.Generic.List<Vector3>();

        Vector3 Lump(Vector3 at)
        {
            at.Normalize();
            float bump = Mathf.PerlinNoise(at.x * 1.3f + 5.2f, at.y * 1.3f + at.z * 0.9f + 8.7f) - 0.5f;
            return at * (0.5f + bump * 0.16f);
        }

        for (int i = 0; i < f.Length; i += 3)
        {
            Vector3 a = v[f[i]].normalized, b = v[f[i + 1]].normalized, c = v[f[i + 2]].normalized;
            Vector3 ab = a + b, bc = b + c, ca = c + a;

            foreach (Vector3 corner in new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca })
            {
                corners.Add(Lump(corner));
            }
        }

        var order = new int[corners.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        mesh = new Mesh { name = "SmokePuffMesh" };
        mesh.SetVertices(corners);
        mesh.SetTriangles(order, 0);
        mesh.RecalculateNormals(); // no shared corners: flat faces
        Vector3[] normals = mesh.normals;
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.Slerp(normals[i], corners[i].normalized, 0.5f);
        mesh.normals = normals;
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static void RunFromCommandLine()
    {
        SetUp();
        Shots();
    }

    private static ShellBarrage.Layer Of(ParticleSystem system, int count, bool onGround = false)
    {
        return new ShellBarrage.Layer { system = system, count = count, onGround = onGround };
    }

    // The same burst larger or smaller: thrown as much higher as it is wider.
    private static ParticleSystem Sized(ParticleSystem ps, float scale)
    {
        MainModule main = ps.main;
        main.startSize = new MinMaxCurve(main.startSize.constantMin * scale, main.startSize.constantMax * scale);
        float speed = Mathf.Sqrt(scale);
        main.startSpeed = main.startSpeed.mode == ParticleSystemCurveMode.Constant
            ? new MinMaxCurve(main.startSpeed.constant * speed)
            : new MinMaxCurve(main.startSpeed.constantMin * speed, main.startSpeed.constantMax * speed);
        main.startLifetime = new MinMaxCurve(main.startLifetime.constantMin * speed, main.startLifetime.constantMax * speed);
        ShapeModule shape = ps.shape;
        shape.radius *= scale;
        return ps;
    }

    private static ParticleSystem Tinted(ParticleSystem ps, MinMaxGradient colour)
    {
        MainModule main = ps.main;
        main.startColor = colour;
        return ps;
    }

    private static AudioClip Clip(string name)
    {
        string path = Sounds + name + ".mp3";
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;

        if (importer == null)
        {
            Debug.LogError("[Shelling] Missing " + path);
            return null;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;

        // Mono, or it does not come from where the shell lands.
        if (!importer.forceToMono || settings.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            importer.forceToMono = true;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    // ---- What a shell looks like, from the first instant on ----

    private static ParticleSystem Flash(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Flash", material, 40);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(0.07f, 0.12f);
        main.startSpeed = 0f;
        main.startSize = new MinMaxCurve(15f, 24f);
        main.startColor = new Color(1f, 0.82f, 0.5f, 0.95f);
        Point(ps, 0.6f);
        Fade(ps, 0f, 0.3f);
        return ps;
    }

    private static ParticleSystem Fire(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Fire", material, 120);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = new MinMaxCurve(3f, 9f);
        main.startSize = new MinMaxCurve(5f, 9f);
        main.startColor = new MinMaxGradient(new Color(1f, 0.72f, 0.5f, 1f), new Color(0.85f, 0.5f, 0.32f, 1f));
        Cone(ps, 38f, 0.6f);
        Grow(ps, 0.6f, 1.2f);
        Fade(ps, 0f, 0.6f);
        Borrow(ps, "BigExplosion", "BigExplosion", null, "InitialModule.startColor", "ColorModule");
        return ps;
    }

    // The column of earth thrown up, falling back on itself.
    private static ParticleSystem Earth(Transform root, string name, Material material, float angle, Vector2 speed, Vector2 size)
    {
        ParticleSystem ps = NewSystem(root, name, material, 700);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(1.5f, 2.8f);
        main.startSpeed = new MinMaxCurve(speed.x, speed.y);
        main.startSize = new MinMaxCurve(size.x, size.y);
        main.startColor = new MinMaxGradient(new Color(0.13f, 0.1f, 0.075f, 1f), new Color(0.27f, 0.21f, 0.16f, 1f));
        main.gravityModifier = 1.5f;
        Cone(ps, angle, 1f);
        Grow(ps, 0.6f, 1.7f);
        Fade(ps, 0.01f, 0.7f);
        Borrow(ps, "DustExplosion", "DustExplosion", "ShellEarth");
        return ps;
    }

    // Lumps of ground, faceted like everything else here.
    private static ParticleSystem Clods(Transform root)
    {
        const string path = "Assets/Data/Ambience/ShellClod.mat";
        Material earth = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (earth == null)
        {
            earth = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.24f, 0.18f, 0.13f) };
            earth.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(earth, path);
        }

        ParticleSystem ps = NewSystem(root, "Clods", earth, 600);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(1.6f, 2.6f);
        main.startSpeed = new MinMaxCurve(9f, 24f);
        main.startSize = new MinMaxCurve(0.08f, 0.3f);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.9f;
        Cone(ps, 34f, 0.5f);

        RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new MinMaxCurve(-6f, 6f);

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        renderer.receiveShadows = true;
        return ps;
    }

    // Kicked out along the ground.
    private static ParticleSystem Dust(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Dust", material, 500);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(1.2f, 2.4f);
        main.startSpeed = new MinMaxCurve(8f, 15f);
        main.startSize = new MinMaxCurve(2.6f, 5f);
        main.startColor = new MinMaxGradient(new Color(0.42f, 0.36f, 0.29f, 0.85f), new Color(0.33f, 0.28f, 0.22f, 0.75f));

        ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.8f;
        ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.8f;
        drag.dampen = 0.11f;
        Grow(ps, 0.6f, 2.1f);
        Fade(ps, 0.03f, 0.5f);
        Borrow(ps, "DustExplosion", "DustExplosion", "ShellEarth");
        return ps;
    }

    // Hangs a while and drifts off; gone before the middle opens.
    private static ParticleSystem Smoke(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Smoke", material, 600);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(4.5f, 8f);
        main.startSpeed = new MinMaxCurve(2f, 13f);
        main.startSize = new MinMaxCurve(6f, 10f);
        main.startColor = new MinMaxGradient(new Color(0.2f, 0.18f, 0.16f, 0.95f), new Color(0.36f, 0.33f, 0.29f, 0.85f));
        Cone(ps, 22f, 1.4f);

        LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.9f;
        drag.dampen = 0.06f;

        ForceOverLifetimeModule wind = ps.forceOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = 0.5f;
        wind.y = 0.25f;
        wind.z = 0.12f;
        Grow(ps, 0.45f, 1.9f);
        Fade(ps, 0.04f, 0.5f);
        Borrow(ps, "BigExplosion", "AdditonalSmoke");
        return ps;
    }

    // A shrapnel shell's puff: out at once in all directions, then hanging.
    private static ParticleSystem Puff(Transform root, Material material, MinMaxGradient colour)
    {
        ParticleSystem ps = NewSystem(root, "Puff", material, 300);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(3f, 5.5f);
        main.startSpeed = new MinMaxCurve(2f, 9f);
        main.startSize = new MinMaxCurve(2.4f, 4.4f);
        main.startColor = colour;

        ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.5f;

        LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.5f;
        drag.dampen = 0.16f;

        ForceOverLifetimeModule wind = ps.forceOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = 0.5f;
        wind.y = -0.05f;
        wind.z = 0.12f;
        Grow(ps, 0.4f, 1.6f);
        Fade(ps, 0.01f, 0.4f);
        return ps; // the plain soft puff: the pack's smoke is dark or sandy
    }

    // Where the balls strike: small spurts of earth over a wide patch.
    private static ParticleSystem Kicks(Transform root, Material material)
    {
        ParticleSystem ps = NewSystem(root, "Kicks", material, 500);
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(0.6f, 1.3f);
        main.startSpeed = new MinMaxCurve(0.5f, 2.5f);
        main.startSize = new MinMaxCurve(0.7f, 1.7f);
        main.startColor = new MinMaxGradient(new Color(0.3f, 0.24f, 0.18f, 0.95f), new Color(0.42f, 0.36f, 0.29f, 0.85f));
        Cone(ps, 6f, 8f);
        Grow(ps, 0.4f, 1.6f);
        Fade(ps, 0.01f, 0.4f);
        Borrow(ps, "DustExplosion", "DustExplosion", "ShellEarth");
        return ps;
    }

    // ---- Pieces ----

    private static ParticleSystem NewSystem(Transform parent, string name, Material material, int most)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startRotation = new MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = most;

        EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f; // ShellBarrage emits them

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.maxParticleSize = 3f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return ps;
    }

    // The material and its flipbook from one of the pack's effects. unlit: the
    // name of a copy that does not glow (the pack's dust shines like desert
    // sand); more: other modules to take over.
    private static void Borrow(ParticleSystem ps, string prefab, string system, string unlit = null, params string[] more)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + prefab + ".prefab");
        ParticleSystem from = null;

        foreach (ParticleSystem candidate in source != null ? source.GetComponentsInChildren<ParticleSystem>(true) : new ParticleSystem[0])
        {
            if (candidate.name == system)
            {
                from = candidate;
                break;
            }
        }

        if (from == null)
        {
            Debug.LogWarning("[Shelling] Particle Pack effect " + prefab + "/" + system + " not found; plain puffs instead.");
            return;
        }

        ParticleSystemRenderer fromRenderer = from.GetComponent<ParticleSystemRenderer>();
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = unlit != null ? WithoutGlow(fromRenderer.sharedMaterial, unlit) : fromRenderer.sharedMaterial;
        Copy(fromRenderer, renderer, "m_UseCustomVertexStreams", "m_VertexStreams");
        Copy(from, ps, "UVModule");
        Copy(from, ps, more);
    }

    private static Material WithoutGlow(Material source, string name)
    {
        string path = "Assets/Data/Ambience/" + name + ".mat";
        Material copy = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (copy == null)
        {
            copy = new Material(source);
            copy.SetColor("_EmissionColor", Color.black);
            copy.DisableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(copy, path);
        }

        return copy;
    }

    private static void Copy(Object from, Object to, params string[] properties)
    {
        var source = new SerializedObject(from);
        var target = new SerializedObject(to);

        foreach (string property in properties)
        {
            target.CopyFromSerializedProperty(source.FindProperty(property));
        }

        target.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Point(ParticleSystem ps, float radius)
    {
        ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = radius;
        ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    private static void Cone(ParticleSystem ps, float angle, float radius)
    {
        ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
        ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // cones open along z
    }

    private static void Grow(ParticleSystem ps, float from, float to)
    {
        SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * 2.2f), new Keyframe(1f, to, 0f, 0f)));
    }

    // In by `full`, held until `hold`, then out.
    private static void Fade(ParticleSystem ps, float full, float hold)
    {
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(full > 0f ? 0f : 1f, 0f), new GradientAlphaKey(1f, Mathf.Max(0.001f, full)), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
        ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        colour.color = gradient;
    }

    // ---- Preview: the kinds of shell, and the curtain from the trench ----

    private static void Shots()
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        string folder = Path.GetFullPath("Builds/effect-shots");
        Directory.CreateDirectory(folder);
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        Vector3 Ground(float x, float z) => new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y, z);

        SignalShot(folder + "/strike-signals.png", Ground);
        GrenadeSmokeShots(folder, Ground);
        FlyingShellShot(folder + "/strike-shells.png", Ground);
        StrikeCloudShots(folder, Ground);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        ShellBarrage barrage = go.GetComponent<ShellBarrage>();

        // Every kind side by side, once in its fire and once in its smoke.
        foreach (float age in new[] { 0.3f, 1.1f })
        {
            Step(barrage, 0.01f); // a system that has never run loses its first particles

            for (int i = 0; i < barrage.kinds.Length; i++)
            {
                barrage.ShowBurst(barrage.kinds[i], Ground(91f - i * 23f, 104f), barrage.kinds[i].height);
            }

            Step(barrage, age);
            Shoot(folder + "/shelling-kinds-" + (age < 1f ? "fire" : "smoke") + ".png", Ground(45f, 158f) + Vector3.up * 3f, Quaternion.Euler(-7f, 180f, 0f));
            Object.DestroyImmediate(go);
            go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            barrage = go.GetComponent<ShellBarrage>();
        }

        float time = 0f;
        Step(barrage, 0.01f);

        // Three quarters of the way through, seen from the Allied trench.
        foreach (ShellFall fall in ShellingRules.Plan(1949, barrage.shellsPerSide, 10f))
        {
            if (fall.Time > 7.6f) break;
            Step(barrage, fall.Time - time);
            time = fall.Time;
            float z = Mathf.Lerp(146f - barrage.stopShort, -146f + barrage.stopShort, fall.Allied ? fall.Along : 1f - fall.Along);
            ShellBarrage.Kind kind = barrage.kinds[ShellingRules.Pick(fall.Kind, System.Array.ConvertAll(barrage.kinds, k => k.weight))];
            barrage.ShowBurst(kind, Ground(45f + fall.Across * barrage.halfWidth, z), kind.height);
        }

        Step(barrage, 0.12f);
        Shoot(folder + "/shelling-curtain.png", Ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(-2f, 180f, 0f));
        Object.DestroyImmediate(go);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // nothing saved
    }

    // As the enemy sees a howitzer's mark (left), his own side (middle), and
    // his own side a mortar's (right), five seconds on.
    private static void SignalShot(string path, System.Func<float, float, Vector3> ground)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SignalPath);
        var made = new System.Collections.Generic.List<GameObject>();

        for (int i = 0; i < 3; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            made.Add(go);
            go.transform.position = ground(75f - i * 30f, 90f);
            go.GetComponent<StrikeSignal>().Colour(i > 0, i < 2);

            foreach (ParticleSystem system in go.GetComponentsInChildren<ParticleSystem>())
            {
                system.Simulate(5f, false, true, true);
            }
        }

        Shoot(path, ground(45f, 150f) + Vector3.up * 1.7f, Quaternion.Euler(-6f, 180f, 0f));
        made.ForEach(Object.DestroyImmediate);
    }

    // A smoke barrage on no man's land from the Allied trench; then gas on the
    // Allied front trench from behind it, from inside it, and from above.
    private static void StrikeCloudShots(string folder, System.Func<float, float, Vector3> ground)
    {
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>();
        var made = new System.Collections.Generic.List<GameObject>();
        Vector3 mark = ground(45f, 85f);

        foreach (StrikeShell shell in StrikeRules.Plan(StrikeType.Smoke, 7))
        {
            var cloud = (GameObject)PrefabUtility.InstantiatePrefab(barrage.smokeShellCloud);
            cloud.transform.position = ground(mark.x + shell.X, mark.z + shell.Z);
            made.Add(cloud);

            foreach (ParticleSystem system in cloud.GetComponentsInChildren<ParticleSystem>())
            {
                system.Simulate(12f, false, true, true);
            }
        }

        Shoot(folder + "/strike-smoke.png", ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 180f, 0f));
        Shoot(folder + "/strike-smoke-above.png", mark + new Vector3(0f, 75f, 70f), Quaternion.Euler(48f, 180f, 0f));
        made.ForEach(Object.DestroyImmediate);
        made.Clear();

        GasField.ClearAll();
        GasCloud gas = GasCloud.Show(barrage.gasCloud, GasField.Add(StrikeType.Gas, ground(45f, 144f), Vector3.forward, 7, 0f));

        for (float t = 0f; t < 20f; t += 0.5f)
        {
            gas.StepTo(t);
            gas.puffs.Simulate(0.5f, false, false, false);
        }

        Debug.Log("[Shelling] gas puffs: " + gas.puffs.particleCount);
        Shoot(folder + "/strike-gas.png", ground(52f, 185f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 190f, 0f));
        Shoot(folder + "/strike-gas-inside.png", ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 100f, 0f));
        Shoot(folder + "/strike-gas-above.png", ground(45f, 144f) + new Vector3(0f, 150f, 110f), Quaternion.Euler(55f, 180f, 0f));
        Object.DestroyImmediate(gas.gameObject);
        GasField.ClearAll();
    }

    // A heavy shell (left) and a mortar's (right) every 0.08 s of the last
    // stretch, seen from 26 m; close up at the top.
    private static void FlyingShellShot(string path, System.Func<float, float, Vector3> ground)
    {
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>();
        var made = new System.Collections.Generic.List<GameObject>();
        Vector3 eye = ground(45f, 116f) + Vector3.up * 1.7f;

        void Add(string kind, StrikeType strike, Vector3 at, Vector3 way, float left)
        {
            GameObject model = System.Array.Find(barrage.kinds, k => k.name == kind).model;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            made.Add(go);
            ShellBarrage.PlaceShell(go.transform, strike, at, way, left);
        }

        for (int i = 0; i < 6; i++)
        {
            Add("Heavy", StrikeType.Howitzer, ground(41f, 90f), Vector3.left, i * 0.08f);
            Add("Mortar", StrikeType.Mortar, ground(34f, 90f), Vector3.left, i * 0.08f);
        }

        int n = 0;

        foreach (string kind in new[] { "Heavy", "Howitzer", "Mortar" })
        {
            Add(kind, StrikeType.Howitzer, eye + new Vector3(-1.2f - n++ * 1.1f, 0.6f, -5f), Vector3.left, 0f);
        }

        Shoot(path, eye, Quaternion.Euler(-12f, 180f, 0f));
        made.ForEach(Object.DestroyImmediate);
    }

    // The smoke grenade from 14 m, with posts as tall as a man 4.5 m to either
    // side and one behind it, then from the middle of it.
    private static void GrenadeSmokeShots(string folder, System.Func<float, float, Vector3> ground)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CloudPath);
        Vector3 at = ground(45f, 90f);
        var posts = new System.Collections.Generic.List<GameObject>();

        foreach (Vector3 offset in new[] { new Vector3(4.5f, 0f, 0f), new Vector3(-4.5f, 0f, 0f), new Vector3(0f, 0f, -3f) })
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            post.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            post.transform.position = ground(at.x + offset.x, at.z + offset.z) + Vector3.up * 0.9f;
            posts.Add(post);
        }

        foreach (float age in new[] { 0.4f, 1.2f, 5f, 11f, 5.01f })
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = at;

            foreach (ParticleSystem system in go.GetComponentsInChildren<ParticleSystem>())
            {
                system.Simulate(age, false, true, true);
            }

            bool inside = age == 5.01f;
            Shoot(folder + "/smoke-grenade-" + (inside ? "inside" : age.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) + ".png",
                (inside ? at + Vector3.forward * 1f : ground(at.x, at.z + 14f)) + Vector3.up * 1.7f, Quaternion.Euler(inside ? 0f : 2f, 180f, 0f));
            Object.DestroyImmediate(go);
        }

        posts.ForEach(Object.DestroyImmediate);
    }

    private static void Step(ShellBarrage barrage, float seconds)
    {
        foreach (ParticleSystem system in barrage.GetComponentsInChildren<ParticleSystem>())
        {
            system.Simulate(Mathf.Max(0f, seconds), false, false, false);
        }
    }

    private static void Shoot(string path, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("ShellingShotCamera");
        Camera camera = go.AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(position, rotation);
        camera.fieldOfView = 60f;
        camera.farClipPlane = 1500f;
        var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; // as in the game
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(go);
    }
}
