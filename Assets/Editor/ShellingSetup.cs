using System.IO;
using System.Linq;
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
public static partial class ShellingSetup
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

        barrage.smokeShellCloud = SmokeShellCloud();
        barrage.gasCloud = GasCloudPrefab();
        if (barrage.strikeFlare == null) barrage.strikeFlare = StrikeFlarePrefab();

        EditorUtility.SetDirty(barrage);
        PrefabUtility.SavePrefabAsset(barrage.gameObject);
    }

    // SmokeRules.Shell: 10 m round, up in 2.4 s, thinning from 24 s, gone by 30.
    private static GameObject SmokeShellCloud()
    {
        const string path = CloudFolder + "/SmokeShellCloud.prefab";
        GameObject cloud = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (cloud != null && cloud.GetComponent<SmokeCloud>() != null) return cloud;

        var root = new GameObject("SmokeShellCloud");
        SmokeCloud smoke = root.AddComponent<SmokeCloud>();
        smoke.fromShell = true;
        smoke.gone = new Vector2(26.5f, 31f);
        smoke.puffs = FlowPuffs(root.transform, 21);
        cloud = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[Shelling] Made " + path);
        return cloud;
    }

    // Puffs that SmokeCloud sends where they go.
    private static ParticleSystem FlowPuffs(Transform root, uint seed)
    {
        ParticleSystem ps = CloudPart(root, "Cloud", PuffMaterial(), PuffMesh(), seed, 260);
        MainModule main = ps.main;
        main.loop = true;
        main.startSpeed = 0f;
        Creep(ps);
        return ps;
    }

    // To where it goes in the first tenth of its life, and on from there at next
    // to no speed (SmokeCloud.Speed).
    private static void Creep(ParticleSystem ps)
    {
        const float moves = SmokeCloud.MovesFor, creep = SmokeCloud.CreepShare;
        float slope = (creep - 1f) / moves;
        VelocityOverLifetimeModule speed = ps.velocityOverLifetime;
        speed.enabled = true;
        speed.speedModifier = new MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, slope), new Keyframe(moves, creep, slope, 0f), new Keyframe(1f, creep * 0.5f, 0f, 0f)));
    }

    // A flare strike's flare: a tin that burns at its lower end (the middle of the
    // prefab), eight lines and a parachute of eight panels, more than life size
    // to be seen from the ground, and a trail of the strike signal's colours in
    // the grenade's low-poly puffs.
    private static StrikeFlare StrikeFlarePrefab()
    {
        const string path = CloudFolder + "/StrikeFlare.prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made.GetComponent<StrikeFlare>();

        var root = new GameObject("StrikeFlare");
        StrikeFlare flare = root.AddComponent<StrikeFlare>();
        flare.swing = new GameObject("Swing").transform;
        flare.swing.SetParent(root.transform, false);

        MeshRenderer model = new GameObject("Model").AddComponent<MeshRenderer>();
        model.transform.SetParent(flare.swing, false);
        model.gameObject.AddComponent<MeshFilter>().sharedMesh = FlareMesh();
        model.sharedMaterials = new[] { FlareCloth("FlareSilk", new Color(0.86f, 0.83f, 0.74f), 0.16f), ShellSteel(ShellFolder()) };
        model.shadowCastingMode = ShadowCastingMode.Off;

        StrikeSignal signal = AssetDatabase.LoadAssetAtPath<GameObject>(SignalPath).GetComponent<StrikeSignal>();
        flare.friendlySmoke = FlareSmoke(root.transform, "Smoke Cloud (friend)", signal.friendlyColour, 0.5f);
        flare.enemySmoke = FlareSmoke(root.transform, "Smoke Cloud (enemy)", signal.enemyColour, 0.9f);

        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[Shelling] Made " + path);
        return made.GetComponent<StrikeFlare>();
    }

    // Blown off to the side at once, or it would hide the parachute.
    private static ParticleSystem FlareSmoke(Transform root, string name, Color colour, float opacity)
    {
        string path = "Assets/Data/Ambience/FlareSmoke" + (name.Contains("friend") ? "Friend" : "Enemy") + ".mat";
        Material smoke = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (smoke == null)
        {
            smoke = new Material(Shader.Find("Wire and Warfare/Smoke Puff"));
            smoke.SetColor("_LightColor", Color.Lerp(colour, Color.white, 0.38f));
            smoke.SetColor("_ShadeColor", Color.Lerp(colour, Color.black, 0.22f));
            smoke.SetColor("_InsideColor", Color.Lerp(colour, Color.white, 0.15f));
            smoke.SetFloat("_Opacity", opacity);
            AssetDatabase.CreateAsset(smoke, path);
        }

        ParticleSystem ps = NewSystem(root, name, smoke, 90);
        ps.transform.localPosition = Vector3.up * 0.55f;
        MainModule main = ps.main;
        main.startLifetime = new MinMaxCurve(6.5f, 9f);
        main.startSpeed = new MinMaxCurve(0.1f, 0.5f);
        main.startSize = new MinMaxCurve(1.1f, 1.9f);
        Point(ps, 0.12f);

        EmissionModule emission = ps.emission;
        emission.rateOverTime = 7f;

        VelocityOverLifetimeModule wind = ps.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = new MinMaxCurve(0.95f, 1.25f);
        wind.y = new MinMaxCurve(0.15f, 0.4f);
        wind.z = new MinMaxCurve(0.2f, 0.4f);

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = PuffMesh();
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sortMode = ParticleSystemSortMode.None;
        SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f, 0f, 2.2f), new Keyframe(0.35f, 0.8f, 0.9f, 0.9f), new Keyframe(0.75f, 1f, 0f, 0f), new Keyframe(1f, 0f, -5f, 0f)));
        return ps;
    }

    private static string ShellFolder()
    {
        const string folder = CloudFolder + "/Shells";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(CloudFolder, "Shells");
        return folder;
    }

    // Lit from below by what it carries, whatever the light: it glows a little.
    private static Material FlareCloth(string name, Color colour, float glow)
    {
        string path = "Assets/Data/Ambience/" + name + ".mat";
        Material cloth = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (cloth != null) return cloth;

        cloth = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
        cloth.SetFloat("_Smoothness", 0f);
        cloth.SetFloat("_Cull", 0f);
        cloth.doubleSidedGI = true;
        cloth.EnableKeyword("_EMISSION");
        cloth.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        cloth.SetColor("_EmissionColor", colour * glow);
        AssetDatabase.CreateAsset(cloth, path);
        return cloth;
    }

    // Part 0: parachute and lines, part 1: the tin. Flat faces.
    private static Mesh FlareMesh()
    {
        const string path = "Assets/Data/Ambience/StrikeFlareMesh.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;

        const int panels = 8;
        const float rim = 1.35f, rimAt = 2.9f, top = 3.75f, tin = 0.13f, tinTop = 0.75f;
        var corners = new System.Collections.Generic.List<Vector3>();
        var silk = new System.Collections.Generic.List<int>();
        var steel = new System.Collections.Generic.List<int>();

        void Face(System.Collections.Generic.List<int> part, params Vector3[] at)
        {
            for (int i = 2; i < at.Length; i++)
            {
                foreach (Vector3 corner in new[] { at[0], at[i - 1], at[i] })
                {
                    part.Add(corners.Count);
                    corners.Add(corner);
                }
            }
        }

        Vector3 Round(float turn, float radius, float up)
        {
            float a = turn / panels * Mathf.PI * 2f;
            return new Vector3(Mathf.Sin(a) * radius, up, Mathf.Cos(a) * radius);
        }

        for (int i = 0; i < panels; i++)
        {
            // Each panel bulges a little between its lines, its hem drawn up.
            Vector3 a0 = Round(i, rim, rimAt), a1 = Round(i, rim * 0.78f, rimAt + 0.52f), b0 = Round(i + 1, rim, rimAt), b1 = Round(i + 1, rim * 0.78f, rimAt + 0.52f);
            Vector3 m0 = Round(i + 0.5f, rim * 1.0f, rimAt + 0.12f), m1 = Round(i + 0.5f, rim * 0.8f, rimAt + 0.58f);
            Vector3 crown = new Vector3(0f, top, 0f);
            Face(silk, a0, m0, m1, a1);
            Face(silk, m0, b0, b1, m1);
            Face(silk, a1, m1, crown);
            Face(silk, m1, b1, crown);

            // A line: two thin strips crossed.
            Vector3 low = Vector3.up * tinTop, aside = Vector3.Cross(a0 - low, Vector3.up).normalized * 0.014f, off = Vector3.Cross(a0 - low, aside).normalized * 0.014f;
            Face(silk, low - aside, low + aside, a0 + aside, a0 - aside);
            Face(silk, low - off, low + off, a0 + off, a0 - off);

            Vector3 t0 = Round(i, tin, 0.02f), t1 = Round(i + 1, tin, 0.02f), t2 = Round(i + 1, tin, tinTop), t3 = Round(i, tin, tinTop);
            Face(steel, t0, t1, t2, t3);
            Face(steel, t3, t2, Vector3.up * (tinTop + 0.06f));
            Face(steel, t1, t0, Vector3.up * 0.02f);
        }

        mesh = new Mesh { name = "StrikeFlareMesh" };
        mesh.SetVertices(corners);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(silk, 0);
        mesh.SetTriangles(steel, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Its look is in ShellingSetup.Gas.cs.
    private static GasCloud GasCloudPrefab()
    {
        const string path = CloudFolder + "/GasCloud.prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);

        if (made != null)
        {
            GasCloud old = made.GetComponent<GasCloud>();

            if (old.layer == null || !old.puffs.GetComponent<ParticleSystemRenderer>().enableGPUInstancing) // from before it was soft
            {
                Soften(old);
                PrefabUtility.SavePrefabAsset(made);
            }

            return old;
        }

        var root = new GameObject("GasCloud");
        ParticleSystem ps = NewSystem(root.transform, "Puffs", GasMaterial(), 1400);
        MainModule main = ps.main;
        main.startSize3D = true;
        main.startRotation3D = true;
        main.startSpeed = 0f;
        Swell(ps, 0.08f, 0.82f);
        Creep(ps);
        GasCloud cloud = root.AddComponent<GasCloud>();
        cloud.puffs = ps;
        Soften(cloud);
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

    // The cloud of SmokeRules, which the garrison goes by: 5 m round, up in
    // 1.2 s, thinning from 10 s, gone soon after 12. Fixed seeds, so it is
    // the same on every screen. Low-poly puffs, like the rest of the game (the
    // user found soft smoke sprites too realistic): they grow and shrink
    // instead of fading. The shader makes the whole cloud a little see-through.
    private static void SetUpGrenadeSmoke()
    {
        GrenadeVisuals visuals = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>("Assets/Resources/GrenadeVisuals.asset");
        GameObject cloud = AssetDatabase.LoadAssetAtPath<GameObject>(CloudPath);

        if (cloud == null || cloud.GetComponent<SmokeCloud>() == null)
        {
            Material smoke = PuffMaterial();
            Mesh puff = PuffMesh();
            var root = new GameObject("SmokeGrenadeCloud");

            SmokeCloud flow = root.AddComponent<SmokeCloud>();
            flow.puffs = FlowPuffs(root.transform, 11);

            // Small ones bubbling off the outside, so it is never still.
            ParticleSystem loose = CloudPart(root.transform, "Loose", smoke, puff, 13, 40);
            flow.loose = loose;
            MainModule main = loose.main;
            main.loop = true;
            main.startLifetime = new MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = 0f;
            main.startSize = new MinMaxCurve(0.7f, 1.4f);
            main.startColor = new MinMaxGradient(Color.white, new Color(0.94f, 0.94f, 0.94f));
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
            EmissionModule emission = jet.emission;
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

        if (visuals != null && visuals.smokeFx != cloud && (visuals.smokeFx == null || visuals.smokeFx.name == cloud.name))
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
        StrikeFlareShot(folder + "/strike-flares.png", Ground);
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

    // Howitzer shells as they lie in the ground with their fuses burning, from a man's eyes at 3.5 m, a post 1.8 m tall
    // beside them. Only a picture (Builds/effect-shots/shell-lies.png), nothing saved. Batch: ShellingSetup.LyingFromCommandLine.
    public static void LyingFromCommandLine()
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        string folder = Path.GetFullPath("Builds/effect-shots");
        Directory.CreateDirectory(folder);
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>();
        Physics.SyncTransforms();
        Vector3 middle = new Vector3(45f, 0f, 90f);
        int n = 0;

        foreach (string kind in new[] { "Howitzer", "Heavy", "Black smoke" })
        {
            Vector3 at = middle + Vector3.right * (n++ - 1) * 1.3f;
            at.y = ShellBarrage.GroundY(at, out bool earth);
            var shell = (GameObject)PrefabUtility.InstantiatePrefab(System.Array.Find(barrage.kinds, k => k.name == kind).model);
            ShellBarrage.Stick(shell.transform, StrikeType.Howitzer, at, new Vector3(0.8f, 0f, -0.6f));
            Debug.Log("[Shelling] " + kind + " lies at " + at.ToString("0.00") + ", earth " + earth + ", " + shell.GetComponentInChildren<MeshRenderer>().bounds.size.ToString("0.00"));
        }

        GameObject man = GameObject.CreatePrimitive(PrimitiveType.Cube);
        man.transform.localScale = new Vector3(0.1f, 1.8f, 0.1f);
        Vector3 beside = middle + new Vector3(-2.2f, 0f, 0f);
        beside.y = ShellBarrage.GroundY(beside, out _) + 0.9f;
        man.transform.position = beside;
        Vector3 eye = middle + Vector3.forward * 3.5f;
        eye.y = ShellBarrage.GroundY(eye, out _) + 1.6f;
        Shoot(folder + "/shell-lies.png", eye, Quaternion.Euler(16f, 180f, 0f));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // nothing saved
    }

    // The Officer's work of late, looked at in one go. Batch: ShellingSetup.
    // CloudsFromCommandLine.
    public static void CloudsFromCommandLine()
    {
        SetUpGrenadeSmoke();
        SetUpStrikeKinds();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        string folder = Path.GetFullPath("Builds/effect-shots");
        Directory.CreateDirectory(folder);
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        Vector3 Ground(float x, float z) => new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y, z);
        Physics.SyncTransforms();
        GrenadeSmokeShots(folder, Ground);
        FlowShots(folder, Ground);
        StrikeCloudShots(folder, Ground);
        BunkerCheck(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // nothing saved
    }

    // Only the bunkers: is there a safe spot in one?
    public static void BunkersFromCommandLine()
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        string folder = Path.GetFullPath("Builds/effect-shots");
        Directory.CreateDirectory(folder);
        Physics.SyncTransforms();
        BunkerCheck(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
    }

    // Every manned bunker: of the floor a man can stand on, how much is reached by
    // what is thrown in, or lands outside its door; and is anything reached
    // outside through its walls that has no way round?
    private static void BunkerCheck(string folder)
    {
        var bunkers = Object.FindObjectsByType<GarrisonPost>().GroupBy(BunkerOf).ToArray();
        var worst = new System.Collections.Generic.Dictionary<string, (float share, Vector3 at, string where)>();
        var sum = new System.Collections.Generic.Dictionary<string, float>();
        double slowest = 0;
        int rooms = 0;

        foreach (var bunker in bunkers)
        {
            Vector3 middle = bunker.Aggregate(Vector3.zero, (all, post) => all + post.transform.position) / bunker.Count();
            var floor = new System.Collections.Generic.List<Vector3>();
            const float apart = 0.3f;
            var seen = new System.Collections.Generic.HashSet<(int, int)> { (0, 0) };
            var next = new System.Collections.Generic.Queue<(int, int)>();
            next.Enqueue((0, 0));
            Vector3 Spot((int x, int z) cell) => new Vector3(middle.x + cell.x * apart, middle.y + 1.1f, middle.z + cell.z * apart);

            // From the middle of the room as far as there is a way and a roof.
            while (next.Count > 0 && floor.Count < 2000)
            {
                (int x, int z) = next.Dequeue();
                Vector3 here = Spot((x, z));

                if (CloudGround.Clear(here, here + Vector3.up * 6f))
                {
                    continue;
                }

                floor.Add(new Vector3(here.x, CloudGround.FloorUnder(here), here.z));

                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (!seen.Contains((x + dx, z + dz)) && CloudGround.Clear(here, Spot((x + dx, z + dz))))
                    {
                        seen.Add((x + dx, z + dz));
                        next.Enqueue((x + dx, z + dz));
                    }
                }
            }

            if (floor.Count < 20)
            {
                Debug.Log("[Shelling] BUNKER at " + middle + ": no room found (" + floor.Count + ")");
                continue;
            }

            rooms++;
            Vector3 centre = floor.Aggregate(Vector3.zero, (a, b) => a + b) / floor.Count;
            Vector3 corner = floor.OrderByDescending(spot => (spot - centre).sqrMagnitude).First();

            foreach ((string what, FlowStyle style, Vector3 from) in new[]
            {
                ("smoke grenade in the middle", SmokeRules.Grenade.Flow, middle), ("smoke grenade in a corner", SmokeRules.Grenade.Flow, corner),
                ("fire in the middle", FireRules.Flow(4.47f), middle), ("fire in a corner", FireRules.Flow(4.47f), corner), ("gas in the middle", GasRules.Flow, middle)
            })
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var flow = new CloudFlow(CloudGround.Here, style, 7);
                flow.Let(from.x, CloudGround.FloorUnder(from + Vector3.up * 0.3f), from.z, 0f);
                flow.Finish();
                slowest = System.Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
                Vector3[] safe = floor.Where(spot => !flow.TryReach(spot.x, spot.y, spot.z, out FlowCell _)).ToArray();
                float share = 1f - safe.Length / (float)floor.Count;
                sum[what] = (sum.TryGetValue(what, out float had) ? had : 0f) + share;

                if (!worst.TryGetValue(what, out var least) || share < least.share)
                {
                    worst[what] = (share, middle, safe.Length == 0 ? "-" : (safe[0] - middle).ToString("0.0") + ", let out at " + (from - middle).ToString("0.0"));
                }
            }
        }

        foreach (var pair in worst)
        {
            Debug.Log("[Shelling] BUNKERS " + pair.Key + ": on average " + (sum[pair.Key] / rooms * 100f).ToString("0.0") + "% of the floor of " + rooms + ", the least " + (pair.Value.share * 100f).ToString("0.0")
                + "% at " + pair.Value.at.ToString("0") + ", safe there: " + pair.Value.where);
        }

        Debug.Log("[Shelling] BUNKERS slowest flow " + slowest.ToString("0.0") + " ms");
        BridgeCheck();
    }

    // Under a bridge and on it: how far along it goes there, against open ground,
    // and whether anyone on the other side of the deck gets any of it.
    private static void BridgeCheck()
    {
        foreach (Transform bridge in Object.FindObjectsByType<Transform>().Where(t => t.name.StartsWith("Bld_Bridge_0") && !t.name.Contains("LOD")
            && t.parent != null && !t.parent.name.StartsWith("Bld_Bridge") && t.gameObject.activeInHierarchy).OrderBy(t => t.position.x * 1000f + Mathf.Abs(t.position.z)).GroupBy(t => Mathf.RoundToInt(t.position.x)).Select(g => g.First()))
        {
            Vector3 at = bridge.position;
            Physics.SyncTransforms();
            float deck = CloudGround.FloorUnder(new Vector3(at.x, at.y + 12f, at.z));
            Terrain terrain = Terrain.activeTerrain;
            float bed = terrain.SampleHeight(at) + terrain.transform.position.y;
            var log = new System.Text.StringBuilder("[Shelling] BRIDGE at " + at.ToString("0") + ", deck " + (deck - bed).ToString("0.0") + " m over the ground:");

            foreach ((string what, FlowStyle style) in new[] { ("smoke", SmokeRules.Grenade.Flow), ("fire", FireRules.Flow(4.47f)), ("gas", GasRules.Flow) })
            {
                foreach (bool under in new[] { true, false })
                {
                    var flow = new CloudFlow(CloudGround.Here, style, 7);
                    var from = new Vector3(at.x, under ? bed : deck, at.z);
                    flow.Let(from.x, from.y, from.z, 0f);
                    flow.Finish();
                    int through = 0, asked = 0, onDeck = 0;

                    // A man on the deck above it, or on the ground below it, 1.5 m about.
                    for (int i = 0; i < 9; i++)
                    {
                        var man = new Vector3(at.x + (i % 3 - 1) * 1.2f, 0f, at.z + (i / 3 - 1) * 1.2f);
                        man.y = under ? CloudGround.FloorUnder(new Vector3(man.x, deck + 1f, man.z)) : terrain.SampleHeight(man) + terrain.transform.position.y;
                        asked++;
                        if (flow.TryReach(man.x, man.y, man.z, out FlowCell cell) && Mathf.Abs(cell.Floor - man.y) > 1.5f) through++;
                        else if (flow.TryReach(man.x, man.y, man.z, out _)) onDeck++;
                    }

                    log.Append("\n   ").Append(what).Append(under ? " under it: furthest " : " on it: furthest ").Append(flow.Cells.Max(c => new Vector2(c.X - at.x, c.Z - at.z).magnitude).ToString("0.0"))
                        .Append(" m, floors ").Append(flow.Cells.Min(c => c.Floor - bed).ToString("0.0")).Append(" to ").Append(flow.Cells.Max(c => c.Floor - bed).ToString("0.0")).Append(" m; of 9 men on the other side ")
                        .Append(through).Append(" get it through the deck, ").Append(onDeck).Append(" because it came round to them");
                }
            }

            Debug.Log(log.ToString());
        }
    }

    // The men of one bunker stand close together.
    private static int BunkerOf(GarrisonPost post)
    {
        GarrisonPost[] all = Object.FindObjectsByType<GarrisonPost>().OrderBy(other => other.transform.GetSiblingIndex()).ToArray();
        return System.Array.FindIndex(all, other => (other.transform.position - post.transform.position).sqrMagnitude < 49f);
    }

    // As it stands after so many seconds.
    private static SmokeCloud ShowCloud(GameObject prefab, Vector3 at, float seconds)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = at;
        SmokeCloud cloud = go.GetComponent<SmokeCloud>();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        SmokeField field = SmokeField.Add(at, cloud.Size);
        double flow = watch.Elapsed.TotalMilliseconds;
        cloud.Plan();
        Debug.Log("[Shelling] smoke at " + at.ToString("0.0") + ": " + field.Flow.Cells.Count + " cells in " + flow.ToString("0.0") + " ms, " + cloud.Puffs
            + " puffs in " + (watch.Elapsed.TotalMilliseconds - flow).ToString("0.0") + " ms, furthest " + field.Flow.Cells.Max(c => c.Run).ToString("0") + " m, last at " + field.Flow.Cells.Max(c => c.At).ToString("0.0") + " s");
        const float step = 0.1f;

        for (float t = 0f; t < seconds; t += step)
        {
            cloud.StepTo(t);

            foreach (ParticleSystem system in go.GetComponentsInChildren<ParticleSystem>())
            {
                system.Simulate(Mathf.Min(step, seconds - t), false, t == 0f, false);
            }
        }

        return cloud;
    }

    // Where the ground is not level and open: a grenade beside a house and in a
    // bunker's door, a grenade and a shell in the front trench.
    private static void FlowShots(string folder, System.Func<float, float, Vector3> ground)
    {
        GameObject grenade = AssetDatabase.LoadAssetAtPath<GameObject>(CloudPath);
        GameObject shell = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>().smokeShellCloud;
        Vector3 trench = ground(40f, 144f);

        for (float x = 36f; x < 48f; x += 0.5f)
        {
            for (float z = 138f; z < 150f; z += 0.5f)
            {
                if (ground(x, z).y < trench.y - 0.02f) trench = ground(x, z);
            }
        }

        foreach ((string name, GameObject prefab, float seconds) in new[] { ("grenade", grenade, 6f), ("shell", shell, 14f) })
        {
            SmokeField.ClearAll();
            SmokeCloud cloud = ShowCloud(prefab, trench, seconds);
            Shoot(folder + "/flow-trench-" + name + ".png", trench + new Vector3(0f, name == "shell" ? 38f : 20f, name == "shell" ? 30f : 15f), Quaternion.Euler(52f, 180f, 0f));
            Object.DestroyImmediate(cloud.gameObject);
        }

        WallCheck(grenade, shell, ground);

        // The nearest house and bunker with a man's room inside.
        foreach (string kind in new[] { "Bld_Bunker_01", "Bld_House" })
        {
            Transform building = Object.FindObjectsByType<MeshCollider>().Select(c => c.transform)
                .Where(t => t.name.StartsWith(kind) || t.parent != null && t.parent.name.StartsWith(kind))
                .Where(t => kind != "Bld_Bunker_01" || t.position.z > 140f && t.position.z < 200f)
                .OrderBy(t => (t.position - ground(45f, 30f)).sqrMagnitude).FirstOrDefault();

            if (building == null)
            {
                Debug.Log("[Shelling] no " + kind);
                continue;
            }

            Bounds box = building.GetComponent<Collider>().bounds;
            Debug.Log("[Shelling] " + building.name + " " + box);
            Vector3 beside = ground(box.center.x, box.max.z + 1f);
            Vector3 inside = ground(box.center.x, box.center.z);

            foreach ((string where, Vector3 at) in new[] { ("beside", beside), ("inside", inside) })
            {
                SmokeField.ClearAll();
                SmokeCloud cloud = ShowCloud(grenade, at, 6f);
                int indoors = SmokeField.Add(at, SmokeRules.Grenade).Flow.Cells.Count(c => box.Contains(new Vector3(c.X, box.center.y, c.Z)) && c.Floor < box.center.y);
                Debug.Log("[Shelling] " + where + " " + building.name + ": " + indoors + " cells indoors");
                string file = folder + "/flow-" + (kind == "Bld_House" ? "house-" : "bunker-") + where;
                Shoot(file + "-out.png", box.center + new Vector3(box.extents.x + 7f, 6f, box.extents.z + 7f), Quaternion.LookRotation(new Vector3(-7f - box.extents.x, -6f, -7f - box.extents.z)));
                Shoot(file + "-in.png", inside + Vector3.up * 1.6f, Quaternion.Euler(0f, where == "beside" ? 0f : 90f, 0f));
                Object.DestroyImmediate(cloud.gameObject);
            }
        }

        SmokeField.ClearAll();
    }

    // A flare strike ten seconds on, as the enemy sees it (red) and as his own
    // side does (blue), the nearest close up.
    private static void StrikeFlareShot(string path, System.Func<float, float, Vector3> ground)
    {
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ShellBarrage>();
        const float seconds = 10f, fall = 0.9f;

        foreach (bool enemy in new[] { true, false })
        {
            var made = new System.Collections.Generic.List<GameObject>();
            Vector3 mark = ground(45f, 90f);

            foreach (StrikeShell shell in StrikeRules.Plan(StrikeType.Flare, 7))
            {
                var flare = (GameObject)PrefabUtility.InstantiatePrefab(barrage.strikeFlare.gameObject);
                made.Add(flare);
                Vector3 burst = ground(mark.x + shell.X, mark.z + shell.Z) + Vector3.up * StrikeRules.Get(StrikeType.Flare).BurstHeight;
                flare.transform.position = burst;
                flare.GetComponent<StrikeFlare>().Colour(enemy);
                GameObject burning = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                burning.transform.SetParent(flare.transform, false);
                burning.transform.localScale = Vector3.one * 0.35f;
                burning.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = enemy ? new Color(1f, 0.24f, 0.05f) : new Color(1f, 0.55f, 0.2f, 0.5f) };
                ParticleSystem smoke = enemy ? flare.GetComponent<StrikeFlare>().enemySmoke : flare.GetComponent<StrikeFlare>().friendlySmoke;

                for (float t = 0f; t < seconds; t += 0.1f)
                {
                    flare.transform.position = burst + Vector3.down * (fall * t);
                    smoke.Simulate(0.1f, false, t == 0f, false);
                }
            }

            Shoot(path.Replace(".png", enemy ? "-enemy.png" : "-friend.png"), ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(-14f, 180f, 0f));

            if (enemy)
            {
                Vector3 near = made[0].transform.position;
                Shoot(path.Replace(".png", "-close.png"), near + new Vector3(-2f, 0.5f, 9f), Quaternion.LookRotation(new Vector3(3f, 1.4f, -9f)));
            }

            made.ForEach(Object.DestroyImmediate);
        }
    }

    // A wall 12 m long and a closed room with one door on open ground: how many
    // puffs stick through, or are where they could not get.
    private static void WallCheck(GameObject grenade, GameObject shell, System.Func<float, float, Vector3> ground)
    {
        Vector3 at = ground(45f, 90f);
        var made = new System.Collections.Generic.List<GameObject>();

        void Block(Vector3 middle, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = at + middle;
            block.transform.localScale = size;
            made.Add(block);
        }

        // Of the puffs at their full size: those whose ball reaches `into` a box.
        int Reaching(SmokeCloud cloud, Bounds box, out int all)
        {
            var puffs = new ParticleSystem.Particle[400];
            all = cloud.puffs.GetParticles(puffs);
            return puffs.Take(all).Count(p => Mathf.Sqrt(box.SqrDistance(p.position)) < p.GetCurrentSize(cloud.puffs) * 0.48f);
        }

        Block(new Vector3(0f, 5f, -1.5f), new Vector3(12f, 12f, 0.3f));
        Physics.SyncTransforms();

        foreach (GameObject prefab in new[] { grenade, shell })
        {
            SmokeField.ClearAll();
            SmokeCloud cloud = ShowCloud(prefab, at, prefab == shell ? 14f : 6f);
            int reach = Reaching(cloud, new Bounds(at + new Vector3(0f, 5f, -3.3f), new Vector3(6f, 12f, 3f)), out int all);
            Debug.Log("[Shelling] WALL " + prefab.name + ": " + reach + " of " + all + " puffs reach behind the middle of it; garrison sees through to there: "
                + !SmokeField.Crosses(at + new Vector3(0f, 1.5f, -2f), at + new Vector3(0f, 1.5f, -4f)));
            Object.DestroyImmediate(cloud.gameObject);
        }

        made.ForEach(Object.DestroyImmediate);
        made.Clear();

        // 5 x 5 m, 2.8 m high, a door 1 m wide to the south.
        Block(new Vector3(0f, 1.2f, 2.5f), new Vector3(5.3f, 3.6f, 0.3f));
        Block(new Vector3(2.5f, 1.2f, 0f), new Vector3(0.3f, 3.6f, 5.3f));
        Block(new Vector3(-2.5f, 1.2f, 0f), new Vector3(0.3f, 3.6f, 5.3f));
        Block(new Vector3(1.55f, 1.2f, -2.5f), new Vector3(2.1f, 3.6f, 0.3f));
        Block(new Vector3(-1.55f, 1.2f, -2.5f), new Vector3(2.1f, 3.6f, 0.3f));
        Block(new Vector3(0f, 2.9f, 0f), new Vector3(5.3f, 0.3f, 5.3f));
        Physics.SyncTransforms();

        foreach (GameObject prefab in new[] { grenade, shell })
        {
            SmokeField.ClearAll();
            SmokeCloud cloud = ShowCloud(prefab, at, prefab == shell ? 14f : 6f);
            int behind = Reaching(cloud, new Bounds(at + new Vector3(0f, 1.5f, 4.3f), new Vector3(5f, 3f, 3f)), out int all);
            int above = Reaching(cloud, new Bounds(at + new Vector3(0f, 4.7f, 0.5f), new Vector3(5f, 3f, 4f)), out _);
            int door = Reaching(cloud, new Bounds(at + new Vector3(0f, 1.2f, -4f), new Vector3(3f, 2f, 2f)), out _);
            Debug.Log("[Shelling] ROOM " + prefab.name + ": of " + all + " puffs " + behind + " reach out behind it, " + above + " through its roof, " + door + " out of its door");
            Object.DestroyImmediate(cloud.gameObject);

            SmokeField.ClearAll();
            cloud = ShowCloud(prefab, at + Vector3.forward * 4f, prefab == shell ? 14f : 6f);
            int inside = Reaching(cloud, new Bounds(at + new Vector3(0f, 1.3f, 0.6f), new Vector3(4.2f, 2.4f, 3f)), out all);
            Debug.Log("[Shelling] ROOM " + prefab.name + " from behind: " + inside + " of " + all + " puffs get in, round by the door");
            Object.DestroyImmediate(cloud.gameObject);
        }

        Block(new Vector3(0f, 1.2f, -2.5f), new Vector3(1.2f, 3.6f, 0.3f));
        Physics.SyncTransforms();

        foreach (Vector3 from in new[] { Vector3.forward * 4f, Vector3.back * 4f, Vector3.zero })
        {
            SmokeField.ClearAll();
            SmokeCloud cloud = ShowCloud(shell, at + from, 14f);
            int inside = Reaching(cloud, new Bounds(at + new Vector3(0f, 1.3f, 0f), new Vector3(4.2f, 2.4f, 4.2f)), out int all);
            Debug.Log("[Shelling] SHUT, let out " + (from == Vector3.zero ? "inside: " : "outside: ") + inside + " of " + all + " puffs are inside");
            Object.DestroyImmediate(cloud.gameObject);
        }

        SmokeField.ClearAll();
        made.ForEach(Object.DestroyImmediate);
        Physics.SyncTransforms();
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
            made.Add(ShowCloud(barrage.smokeShellCloud, ground(mark.x + shell.X, mark.z + shell.Z), 12f).gameObject);
        }

        Shoot(folder + "/strike-smoke.png", ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 180f, 0f));
        Shoot(folder + "/strike-smoke-above.png", mark + new Vector3(0f, 75f, 70f), Quaternion.Euler(48f, 180f, 0f));
        made.ForEach(Object.DestroyImmediate);
        made.Clear();

        GasField.ClearAll();
        GasLayer.Install();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        GasField field = GasField.Add(StrikeType.Gas, ground(45f, 144f), Vector3.forward, 7, 0f);
        Debug.Log("[Shelling] gas: " + field.Flow.Cells.Count + " cells in " + watch.ElapsedMilliseconds + " ms, furthest " + field.Flow.Cells.Max(c => c.Run).ToString("0") + " m, last at " + field.Flow.Cells.Max(c => c.At).ToString("0.0") + " s");
        watch.Restart();
        GasCloud gas = GasCloud.Show(barrage.gasCloud, field);
        gas.StepTo(-1f);
        Debug.Log("[Shelling] gas puffs planned in " + watch.ElapsedMilliseconds + " ms");

        for (float t = 0f; t < 28f; t += 0.5f)
        {
            gas.StepTo(t);
            gas.puffs.Simulate(0.5f, false, false, false);
        }

        Debug.Log("[Shelling] gas puffs: " + gas.puffs.particleCount);
        Shoot(folder + "/strike-gas.png", ground(52f, 185f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 190f, 0f));
        Shoot(folder + "/strike-gas-inside.png", ground(45f, 146f) + Vector3.up * 1.7f, Quaternion.Euler(0f, 100f, 0f));
        Shoot(folder + "/strike-gas-above.png", ground(45f, 144f) + new Vector3(0f, 150f, 110f), Quaternion.Euler(55f, 180f, 0f));
        gas.Forget();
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
            GameObject go = ShowCloud(prefab, at, age).gameObject;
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

    private static float ShotView = 60f;

    private static void Shoot(string path, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("ShellingShotCamera");
        Camera camera = go.AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(position, rotation);
        camera.fieldOfView = ShotView;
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
