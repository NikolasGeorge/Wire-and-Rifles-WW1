using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts the low poly weapon pack models on the weapons (WeaponVisuals in
// Resources) and measures each one from its mesh: where the sights are (aim
// pose), where the barrel ends (muzzle) and where it sits at the hip (butt
// and bore lined up with the Gewehr 98 on the Player prefab). A weapon that
// already has the same model keeps its tuned values (pose, offset, scale);
// to measure one again, clear its Model field first, or run with
// -remeasure / the Re-measure menu item for all of them. Also renders hip and aim pictures of every
// weapon to Builds/weapon-shots (a red cross marks the screen centre).
//
// Command line (Unity closed):
//   Unity.exe -batchmode -quit -projectPath <project>
//     -executeMethod WeaponModelSetup.RunFromCommandLine
public static class WeaponModelSetup
{
    private const string AssetPath = "Assets/Resources/WeaponVisuals.asset";
    private const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
    private const string SeriesV4 = "Assets/Low Poly Weapon Series V 4/Prefabs/Low Poly Series V 4 New/Weapons/";
    private const string Shotguns = "Assets/Low Poly ShotGun Weapon Pack 1/Prefabs/Weapons/";
    private const string Ww2Pack = "Assets/Low Poly Weapon Pack 4_WWII_1/Prefabs/Weapons/";
    private const string ShovelPrefab = "Assets/Low Poly Weapon Series V 4/Prefabs/Low Poly Series V 4 New/Close Combat/Shovel_A.prefab";
    private const string WoodPath = "Assets/Data/Weapons/Weapon Wood.mat";
    private const string WoodSource = SeriesV4 + "WWII_Rifle_A.prefab";

    // Rear sight (or the back of a scope) this far in front of the eye when
    // aiming. The player camera's near clip is 0.1 m.
    private const float EyeToRearSight = 0.14f;
    private const float EyeToScope = 0.13f;

    private sealed class Choice
    {
        public WeaponId weapon;
        public string prefab;
        public string[] hide = new string[0];
        public string optic;            // aim through this part (scope) rather than iron sights
        public bool scopeOverlay;       // fully aimed: hide the model, draw a scope view
        public bool atHolderOrigin;     // keep the model's own pivot at the hip (pistol), or this far from it
        public Vector3 presetOffset;
        public bool hasPresetAim;       // an aim pose already tuned by hand
        public Vector3 presetAim;
        public Vector3 presetAimTurn;
        public float scale = 1f;        // some of the packs are too big
        public string[] woodParts = new string[0];  // get the Weapon Wood material
    }

    // Springfield M1903 with its scope for the scout, M1 carbine for the
    // semi-auto, a pump gun (rail off, wooden stock and pump) as the trench
    // shotgun, the WW1 pack's Lewis gun for support (its own pivot, its grip where
    // the hand is), the same pack's MG 08/15 and, as it was fitted before the Lewis gun,
    // the MG 42.
    // The plain bolt-action keeps the Gewehr 98.
    private static readonly Choice[] Choices =
    {
        new Choice { weapon = WeaponId.ScopedBoltAction, prefab = SeriesV4 + "WWII_Recon_B.prefab",
            optic = "WWII_Recon_B_Optic", scopeOverlay = true },
        // Each side's own (SoldierAnimationSetup.SetUpSideRiflesFromCommandLine).
        new Choice { weapon = WeaponId.ScopedGewehr, prefab = SoldierAnimationSetup.ScopedGewehrPath, optic = "ScopedGewehr98_Optic", scopeOverlay = true },
        new Choice { weapon = WeaponId.LeeEnfield, prefab = SoldierAnimationSetup.LeeEnfieldPath,
            // As far off as the other rifles; its rear sight is higher than the front one.
            hasPresetAim = true, presetAim = new Vector3(0f, -0.0498f, 0.43f), presetAimTurn = new Vector3(-0.65f, 0f, 0f) },
        new Choice { weapon = WeaponId.SemiAutoRifle, prefab = SeriesV4 + "WWII_Rifle_A.prefab",
            hasPresetAim = true, presetAim = new Vector3(0f, -0.032f, 0.35f) },
        new Choice { weapon = WeaponId.Shotgun, prefab = Shotguns + "ShotGun_B.prefab", hide = new[] { "ShotGun_B_Rail" },
            woodParts = new[] { "ShotGun_B_Stock", "ShotGun_B_BarrelGuard" },
            hasPresetAim = true, presetAim = new Vector3(0f, -0.0475f, 0.06f) },
        new Choice { weapon = WeaponId.Lmg, prefab = SoldierAnimationSetup.LewisPath, atHolderOrigin = true, presetOffset = new Vector3(0f, -0.005f, -0.076f),
            hasPresetAim = true, presetAim = new Vector3(0f, -0.057f, 0.596f) },
        new Choice { weapon = WeaponId.Mg08, prefab = SoldierAnimationSetup.Mg08Path, atHolderOrigin = true, presetOffset = new Vector3(0f, -0.005f, -0.205f),
            // Muzzle up a little: its front sight is lower than the rear one, which stands well forward.
            hasPresetAim = true, presetAim = new Vector3(0f, -0.106f, 0.69f), presetAimTurn = new Vector3(-1.62f, 0f, 0f) },
        new Choice { weapon = WeaponId.Mg42, prefab = Ww2Pack + "WWII_LMG_A.prefab", atHolderOrigin = true, presetOffset = new Vector3(0f, 0f, -0.26f),
            hasPresetAim = true, presetAim = new Vector3(0f, -0.17f, 0.44f) },
        new Choice { weapon = WeaponId.Pistol, prefab = Ww2Pack + "WWII_Pistol_A.prefab", atHolderOrigin = true,
            hasPresetAim = true, presetAim = new Vector3(0f, -0.058f, 0.3f) },
        // Held and aimed as far off as that one (SoldierAnimationSetup.HoldLikeThePistol).
        new Choice { weapon = WeaponId.M1911, prefab = SoldierAnimationSetup.M1911Path, atHolderOrigin = true },
        new Choice { weapon = WeaponId.C96, prefab = SoldierAnimationSetup.C96Path, atHolderOrigin = true },
        new Choice { weapon = WeaponId.K98k, prefab = Ww2Pack + "WWII_Recon_A.prefab", scale = 0.8f,
            hasPresetAim = true, presetAim = new Vector3(0f, -0.0364f, 0.45f) },
        new Choice { weapon = WeaponId.Garand, prefab = SeriesV4 + "WWII_Rifle_B.prefab", scale = 0.85f },
        new Choice { weapon = WeaponId.Bar, prefab = SeriesV4 + "WWII_LMG_B.prefab", scale = 0.9f, woodParts = new[] { "WWII_LMG_B_Stock", "WWII_LMG_B_BarrelGuard" } },
        new Choice { weapon = WeaponId.Mp18, prefab = SoldierAnimationSetup.Mp18Path,
            hasPresetAim = true, presetAim = new Vector3(0f, -0.0376f, 0.42f) },
        new Choice { weapon = WeaponId.Mp40, prefab = Ww2Pack + "WWII_SMG_A.prefab", scale = 0.8f,
            hasPresetAim = true, presetAim = new Vector3(0f, -0.0492f, 0.44f) },
        new Choice { weapon = WeaponId.Thompson, prefab = SeriesV4 + "WWII_SMG_B.prefab", scale = 0.9f,
            woodParts = new[] { "WWII_SMG_B_Stock", "WWII_SMG_B_Grip", "WWII_SMG_B_BarrelGuard" } },
        new Choice { weapon = WeaponId.Stg44, prefab = Ww2Pack + "WWII_AR_A.prefab", scale = 0.83f },
        new Choice { weapon = WeaponId.HuntingShotgun, prefab = Shotguns + "ShotGun_E.prefab", scale = 0.9f, hide = new[] { "ShotGun_E_Rail" },
            hasPresetAim = true, presetAim = new Vector3(0f, -0.0388f, 0.2f) },
        // The elites' (SoldierAnimationSetup.Elites.cs).
        new Choice { weapon = WeaponId.TankGewehr, prefab = SoldierAnimationSetup.TankGewehrPath,
            optic = "TankGewehr_Optic", scopeOverlay = true },
        new Choice { weapon = WeaponId.Flamethrower, prefab = SoldierAnimationSetup.FlamethrowerPath,
            hasPresetAim = true, presetAim = new Vector3(0.02f, -0.15f, 0.42f) },
        new Choice { weapon = WeaponId.SawnOff, prefab = SoldierAnimationSetup.SawnOffPath },
    };

    private sealed class Shape
    {
        public Vector3 min;
        public Vector3 max;
        public Vector3 muzzle;
        public Vector3 frontSight;
        public Vector3 rearSight;
        public bool hasOptic;
        public Vector3 opticAxis;   // x, y of the scope's centre line, z of its back end
    }

    [MenuItem("Tools/Wire and Warfare/Set Up Weapon Models", priority = 30)]
    public static void RunFromMenu()
    {
        Debug.Log(SetUp(false));
        Shots();
    }

    [MenuItem("Tools/Wire and Warfare/Re-measure Weapon Models (discards tuned aim poses)", priority = 31)]
    public static void RemeasureFromMenu()
    {
        if (EditorUtility.DisplayDialog("Re-measure Weapon Models",
                "Measures every weapon model again and overwrites the aim poses, hip offsets and scales in WeaponVisuals.", "Re-measure", "Cancel"))
        {
            Debug.Log(SetUp(true));
            Shots();
        }
    }

    public static void RunFromCommandLine()
    {
        Debug.Log(SetUp(System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-remeasure") >= 0));
        Shots();
    }

    internal static string SetUp(bool remeasure)
    {
        SoldierAnimationSetup.LewisGun();
        SoldierAnimationSetup.EliteGuns();
        var log = new StringBuilder("[WeaponModels]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(AssetPath);

        if (visuals == null)
        {
            return "[WeaponModels] " + AssetPath + " not found";
        }

        if (!GewehrAtHip(out Shape gewehr, out _, out _))
        {
            return "[WeaponModels] Could not measure the Gewehr on " + PlayerPrefab;
        }

        log.AppendLine("Gewehr (holder space): butt z " + gewehr.min.z.ToString("F3") + ", muzzle " + gewehr.muzzle.ToString("F3"));
        var entries = new List<WeaponVisuals.WeaponModel>(visuals.models ?? new WeaponVisuals.WeaponModel[0]);
        Material wood = WoodMaterial(log);

        foreach (Choice choice in Choices)
        {
            // In our paint, if it has been made: no rails on that, and its own wood (PackGuns.cs).
            GameObject prefab = SoldierAnimationSetup.OrFinished(choice.prefab);
            if (SoldierAnimationSetup.IsFinished(prefab)) (choice.hide, choice.woodParts) = (new string[0], new string[0]);

            if (prefab == null)
            {
                log.AppendLine(choice.weapon + ": MISSING " + choice.prefab);
                continue;
            }

            WeaponVisuals.WeaponModel entry = entries.Find(e => e != null && e.weapon == choice.weapon);

            if (entry != null && entry.model == prefab && !remeasure)
            {
                entry.hiddenParts = choice.hide;
                entry.scopeOverlay = choice.scopeOverlay;
                entry.partMaterials = WoodParts(choice, wood);
                log.AppendLine(choice.weapon + ": " + prefab.name + " already set, tuned values kept");
                continue;
            }

            if (entry == null)
            {
                entry = new WeaponVisuals.WeaponModel { weapon = choice.weapon };
                entries.Add(entry);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;
            Shape shape = Measure(instance, choice.hide, choice.optic);
            Object.DestroyImmediate(instance);

            float scale = choice.scale;
            Vector3 offset = choice.atHolderOrigin ? choice.presetOffset
                : new Vector3(gewehr.muzzle.x - scale * shape.muzzle.x, gewehr.muzzle.y - scale * shape.muzzle.y,
                    gewehr.min.z - scale * shape.min.z);
            Vector3 aim;

            if (choice.hasPresetAim)
            {
                aim = choice.presetAim;
            }
            else if (shape.hasOptic)
            {
                Vector3 axis = offset + scale * shape.opticAxis;
                aim = new Vector3(-axis.x, -axis.y, EyeToScope - axis.z);
            }
            else
            {
                Vector3 front = offset + scale * shape.frontSight;
                Vector3 rear = offset + scale * shape.rearSight;
                aim = new Vector3(-front.x, -front.y, EyeToRearSight - rear.z);
            }

            entry.model = prefab;
            entry.modelScale = scale;
            entry.modelOffset = offset;
            entry.aimPosition = aim;
            entry.aimEuler = choice.presetAimTurn;
            entry.muzzle = shape.muzzle;
            entry.hiddenParts = choice.hide;
            entry.scopeOverlay = choice.scopeOverlay;
            entry.partMaterials = WoodParts(choice, wood);
            log.AppendLine(choice.weapon + ": " + prefab.name + " length " + (shape.max.z - shape.min.z).ToString("F2")
                + " m, offset " + offset.ToString("F3") + ", aim " + aim.ToString("F3") + ", muzzle " + shape.muzzle.ToString("F3")
                + (shape.hasOptic ? ", scope axis " + shape.opticAxis.ToString("F3")
                    : ", front sight " + shape.frontSight.ToString("F3") + ", rear sight " + shape.rearSight.ToString("F3")));
        }

        // Weapons with no choice above (the plain bolt-action) keep the
        // default rifle: drop stale entries for them.
        entries.RemoveAll(e => e == null || System.Array.Find(Choices, c => c.weapon == e.weapon) == null);
        visuals.models = entries.ToArray();

        if (visuals.shovel == null)
        {
            visuals.shovel = SoldierAnimationSetup.OrFinished(ShovelPrefab);
            log.AppendLine("Shovel: " + (visuals.shovel != null ? visuals.shovel.name : "MISSING " + ShovelPrefab));
        }

        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    private static WeaponVisuals.PartMaterial[] WoodParts(Choice choice, Material wood)
    {
        var parts = new List<WeaponVisuals.PartMaterial>();

        foreach (string part in choice.woodParts)
        {
            if (wood != null) parts.Add(new WeaponVisuals.PartMaterial { part = part, material = wood });
        }

        return parts.ToArray();
    }

    // A flat material in the colour of the carbine's stock, read from the
    // pack's colour atlas (an 8 x 8 grid of swatches): the swatch covering
    // most of the carbine that is brown. Made once; after that it is yours
    // to tune.
    private static Material WoodMaterial(StringBuilder log)
    {
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(WoodPath);

        if (wood != null)
        {
            return wood;
        }

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(WoodSource);
        Renderer sourceRenderer = source != null ? source.GetComponentInChildren<Renderer>(true) : null;
        Material atlasMaterial = sourceRenderer != null ? sourceRenderer.sharedMaterial : null;
        Texture2D atlas = atlasMaterial != null ? atlasMaterial.GetTexture("_BaseMap") as Texture2D : null;

        if (atlas == null)
        {
            log.AppendLine("Wood: no colour atlas on " + WoodSource);
            return null;
        }

        var pixels = new Texture2D(2, 2);
        if (!pixels.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(atlas))))
        {
            log.AppendLine("Wood: could not read " + AssetDatabase.GetAssetPath(atlas) + " (PNG or JPG only): fallback colour");
        }

        var area = new Dictionary<Vector2Int, float>();

        foreach (MeshFilter filter in source.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;

            if (mesh == null || mesh.uv.Length == 0) continue;

            Vector2[] uv = mesh.uv;
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector2 c = (uv[triangles[i]] + uv[triangles[i + 1]] + uv[triangles[i + 2]]) / 3f;
                var cell = new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(c.x * 8f), 0, 7), Mathf.Clamp(Mathf.FloorToInt(c.y * 8f), 0, 7));
                Vector3 a = vertices[triangles[i]];
                float size = Vector3.Cross(vertices[triangles[i + 1]] - a, vertices[triangles[i + 2]] - a).magnitude * 0.5f;
                area.TryGetValue(cell, out float sum);
                area[cell] = sum + size;
            }
        }

        var cells = new List<Vector2Int>(area.Keys);
        cells.Sort((p, q) => area[q].CompareTo(area[p]));
        Color colour = new Color(0.36f, 0.26f, 0.2f);
        string from = "fallback";

        foreach (Vector2Int cell in cells)
        {
            Color c = pixels.GetPixel(cell.x * pixels.width / 8 + pixels.width / 16, cell.y * pixels.height / 8 + pixels.height / 16);

            if (c.r > c.g && c.g > c.b && c.r - c.b > 0.08f)
            {
                colour = c;
                from = "atlas swatch " + cell;
                break;
            }
        }

        Object.DestroyImmediate(pixels);
        wood = new Material(atlasMaterial) { name = "Weapon Wood" };
        wood.SetTexture("_BaseMap", null);
        wood.SetTexture("_MainTex", null);
        wood.SetColor("_BaseColor", colour);
        wood.SetColor("_Color", colour);
        Directory.CreateDirectory(Path.GetDirectoryName(WoodPath));
        AssetDatabase.CreateAsset(wood, WoodPath);
        log.AppendLine("Wood: " + WoodPath + " colour " + colour + " from the " + from);
        return wood;
    }

    // ---------------------------------------------------------------- measuring

    // Vertices of every visible mesh, in the root's space.
    private static Shape Measure(GameObject instance, string[] hide, string optic)
    {
        Transform root = instance.transform;
        var points = new List<Vector3>();
        var opticPoints = new List<Vector3>();

        foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || Within(filter.transform, root, hide))
            {
                continue;
            }

            bool isOptic = optic != null && Within(filter.transform, root, new[] { optic });

            foreach (Vector3 v in filter.sharedMesh.vertices)
            {
                Vector3 p = root.InverseTransformPoint(filter.transform.TransformPoint(v));
                points.Add(p);

                if (isOptic)
                {
                    opticPoints.Add(p);
                }
            }
        }

        return Shapes(points, opticPoints);
    }

    private static Shape Shapes(List<Vector3> points, List<Vector3> opticPoints)
    {
        var shape = new Shape();

        if (points.Count == 0)
        {
            return shape;
        }

        shape.min = points[0];
        shape.max = points[0];

        foreach (Vector3 p in points)
        {
            shape.min = Vector3.Min(shape.min, p);
            shape.max = Vector3.Max(shape.max, p);
        }

        float length = shape.max.z - shape.min.z;

        // Muzzle: the middle of the front face.
        shape.muzzle = Centre(points, p => p.z >= shape.max.z - 0.012f, shape.max.z);

        // Front sight: the highest point on the front 15%. Rear sight: the
        // highest point over the receiver (clear of the butt and the barrel).
        shape.frontSight = Highest(points, p => p.z >= shape.max.z - 0.15f * length);
        shape.rearSight = Highest(points, p => p.z >= shape.min.z + 0.25f * length && p.z <= shape.max.z - 0.3f * length);

        if (opticPoints.Count > 0)
        {
            Vector3 lo = opticPoints[0], hi = opticPoints[0];

            foreach (Vector3 p in opticPoints)
            {
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
            }

            // The centre line from the eyepiece end only: turrets and mounts
            // stick out further along the tube.
            Vector3 eyepiece = Centre(opticPoints, p => p.z <= lo.z + 0.02f, lo.z);
            shape.hasOptic = true;
            shape.opticAxis = eyepiece;
        }

        return shape;
    }

    private static Vector3 Centre(List<Vector3> points, System.Predicate<Vector3> keep, float z)
    {
        bool any = false;
        Vector3 lo = Vector3.zero, hi = Vector3.zero;

        foreach (Vector3 p in points)
        {
            if (!keep(p)) continue;
            lo = any ? Vector3.Min(lo, p) : p;
            hi = any ? Vector3.Max(hi, p) : p;
            any = true;
        }

        return new Vector3((lo.x + hi.x) * 0.5f, (lo.y + hi.y) * 0.5f, z);
    }

    private static Vector3 Highest(List<Vector3> points, System.Predicate<Vector3> keep)
    {
        Vector3 best = new Vector3(0f, float.MinValue, 0f);

        foreach (Vector3 p in points)
        {
            if (keep(p) && p.y > best.y) best = p;
        }

        if (best.y == float.MinValue)
        {
            return Vector3.zero;
        }

        // x: the middle of everything within 3 mm of the top (a post, not one corner).
        return new Vector3(Centre(points, p => keep(p) && p.y >= best.y - 0.003f, 0f).x, best.y, best.z);
    }

    private static bool Within(Transform t, Transform root, string[] names)
    {
        for (Transform at = t; at != null && at != root.parent; at = at.parent)
        {
            if (System.Array.IndexOf(names, at.name) >= 0) return true;
        }

        return false;
    }

    // The default rifle as it sits in the Player prefab's weapon holder.
    private static bool GewehrAtHip(out Shape shape, out Vector3 hipPosition, out Vector3 hipEuler)
    {
        shape = null;
        hipPosition = Vector3.zero;
        hipEuler = Vector3.zero;
        GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefab);

        try
        {
            BoltActionRifle rifle = player.GetComponentInChildren<BoltActionRifle>(true);

            if (rifle == null || rifle.weaponHolder == null)
            {
                return false;
            }

            Transform holder = rifle.weaponHolder;
            hipPosition = holder.localPosition;
            hipEuler = holder.localEulerAngles;
            var points = new List<Vector3>();

            foreach (MeshFilter filter in holder.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || Within(filter.transform, holder, new[] { "WeaponViewModel" })) continue;

                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    points.Add(holder.InverseTransformPoint(filter.transform.TransformPoint(v)));
                }
            }

            shape = Shapes(points, new List<Vector3>());
            return points.Count > 0;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(player);
        }
    }

    // ---------------------------------------------------------------- pictures

    private static void Shots()
    {
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(AssetPath);

        if (visuals == null || !GewehrAtHip(out _, out Vector3 hipPosition, out Vector3 hipEuler))
        {
            return;
        }

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        string folder = Path.GetFullPath("Builds/weapon-shots");
        Directory.CreateDirectory(folder);

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            if (entry == null || entry.model == null) continue;

            WeaponProfile profile = WeaponProfiles.Get(entry.weapon);
            var holder = new GameObject("Holder").transform;
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(entry.model);
            model.transform.SetParent(holder, false);
            model.transform.localPosition = entry.modelOffset;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * entry.modelScale;

            WeaponVisuals.Dress(model, entry);

            var muzzle = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            muzzle.SetParent(model.transform, false);
            muzzle.localPosition = entry.muzzle;
            muzzle.localScale = Vector3.one * 0.015f;
            muzzle.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.yellow };

            holder.SetLocalPositionAndRotation(hipPosition, Quaternion.Euler(hipEuler));
            Shoot(folder, "fp-" + entry.weapon + "-hip", profile.hipFieldOfView);
            holder.SetLocalPositionAndRotation(entry.aimPosition, Quaternion.Euler(entry.aimEuler));
            Shoot(folder, "fp-" + entry.weapon + "-aim", profile.aimFieldOfView);
            Object.DestroyImmediate(holder.gameObject);
        }

        if (visuals.shovel != null)
        {
            GameObject shovel = (GameObject)PrefabUtility.InstantiatePrefab(visuals.shovel);
            shovel.transform.SetLocalPositionAndRotation(visuals.shovelPosition, Quaternion.Euler(visuals.shovelEuler));
            shovel.transform.localScale = Vector3.one * visuals.shovelScale;
            Shoot(folder, "fp-Shovel", 80f);
            Object.DestroyImmediate(shovel);
        }
    }

    // Renders the current scene from the origin (looking down +z) to
    // <folder>/<name>.png with a red cross on the screen centre.
    internal static void Shoot(string folder, string name, float fieldOfView)
    {
        const int width = 1280, height = 720;
        var go = new GameObject("ShotCamera");
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = fieldOfView;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);

        for (int i = -12; i <= 12; i++)
        {
            tex.SetPixel(width / 2 + i, height / 2, Color.red);
            tex.SetPixel(width / 2, height / 2 + i, Color.red);
        }

        tex.Apply();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
