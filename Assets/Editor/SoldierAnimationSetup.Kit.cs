using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Tools > Wire and Warfare > Set Up Soldier Kit: Resources/SoldierKit (caps,
// packs and what each class hangs on itself, per side), every piece fitted
// to the soldier's own shape. What goes where is in Side() below.
// Batch: SoldierAnimationSetup.SetUpKitFromCommandLine, which also renders
// Builds/soldier-shots/kit.png with the men the game's own rules make.
public static partial class SoldierAnimationSetup
{
    private const string KitPath = "Assets/Resources/SoldierKit.asset";

    [MenuItem("Tools/Wire and Warfare/Set Up Soldier Kit", priority = 36)]
    public static void SetUpKitFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            string scene = EditorSceneManager.GetActiveScene().path;
            SetUpKit();

            if (!string.IsNullOrEmpty(scene))
            {
                EditorSceneManager.OpenScene(scene);
            }
        }
    }

    public static void SetUpKitFromCommandLine()
    {
        SetUpKit();
        KitPreviews();
    }

    private static void SetUpKit()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);

        if (kit == null)
        {
            kit = ScriptableObject.CreateInstance<SoldierKit>();
            AssetDatabase.CreateAsset(kit, KitPath);
        }

        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        kit.sides = new[] { Side(Team.AlliedPowers, AlliedSoldier, "Eng", avatar), Side(Team.CentralPowers, CentralSoldier, "Ger", avatar) };
        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
        SetUpFaces(new System.Text.StringBuilder());
        CutMaskStraps(new System.Text.StringBuilder());
        TuckMask(kit, new System.Text.StringBuilder());
    }

    private static SoldierKit.Side Side(Team team, string soldier, string tag, Avatar avatar)
    {
        GameObject Piece(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Characters/Chr_Attach_" + tag + "_" + name + ".prefab");
        var side = new SoldierKit.Side { team = team, cap = Piece("Cap_01"), gasMask = MaskOf(team), pack = Piece("Backpack_01") };

        // The rest pose, as the pack was modelled for: level with the chest,
        // its near face just in the cloth of his back.
        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(soldier));
        man.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        SkinnedMeshRenderer skin = man.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0"));
        Animator animator = man.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            Transform rigRoot = skin.rootBone;

            while (rigRoot.parent != null && rigRoot.parent != man.transform)
            {
                rigRoot = rigRoot.parent;
            }

            animator = rigRoot.gameObject.AddComponent<Animator>();
        }

        animator.avatar = avatar;
        side.hat = ScoutHat(tag, side.cap);
        side.hood = SniperHood(team, tag, man, animator, side.hat);
        side.net = HelmetNet(team, tag, man);
        if (team == Team.CentralPowers) PlainOfficer(side, man, animator);
        Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        var baked = new Mesh();
        skin.BakeMesh(baked);
        Matrix4x4 world = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
        Vector3[] body = baked.vertices.Select(v => world.MultiplyPoint3x4(v)).ToArray();

        // The back between the shoulder blades, at the height of the pack.
        float height = chest.position.y + 0.02f;
        float back = body.Where(p => Mathf.Abs(p.x) < 0.1f && Mathf.Abs(p.y - height) < 0.12f).Min(p => p.z);

        GameObject pack = Object.Instantiate(side.pack);
        Bounds size = pack.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        Vector3[] shape = pack.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0")).SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();

        // Its near face, in the middle: straps and a blanket roll reach
        // further forward round the sides.
        float near = shape.Where(p => Mathf.Abs(p.x - size.center.x) < 0.08f).Max(p => p.z);
        Vector3 at = new Vector3(-size.center.x, height - size.center.y, back + 0.025f - near);
        side.packPosition = chest.InverseTransformPoint(at);
        side.packEuler = (Quaternion.Inverse(chest.rotation) * Quaternion.identity).eulerAngles;
        side.packDepth = Mathf.Max(0f, near - shape.Where(p => Mathf.Abs(p.x - size.center.x) < 0.12f).Min(p => p.z) - 0.05f);

        // ---- What hangs on him ----

        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Bounds pouches = man.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds;
        float belt = pouches.center.y;
        float packOut = at.z + shape.Where(p => Mathf.Abs(p.x - size.center.x) < 0.1f).Min(p => p.z);
        float packLow = at.y + size.min.y;
        float packSide = shape.Where(p => p.y < size.center.y).Max(p => p.x) + at.x;
        var items = new List<SoldierKit.Item>();

        // The cloth at an angle round him (0 = front, 90 = his right).
        Vector3 Skin(float degrees, float y)
        {
            Vector3 way = Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, way);
            var near = body.Where(p => Mathf.Abs(p.y - y) < 0.05f && Mathf.Abs(Vector3.Dot(p, across)) < 0.05f && Mathf.Abs(p.x) < 0.35f).ToArray();
            return way * near.Max(p => Vector3.Dot(p, way)) + Vector3.up * y;
        }

        // turn: the model's own pose before it is faced outwards. sunk: how
        // far its near face goes in; outer: put its far face there instead.
        void Hang(string label, GameObject prefab, Transform bone, HumanBodyBones boneId, Vector3 point, Vector3 outward, Vector3 turn, float scale,
            PlayerClass[] classes, int oneIn = 1, bool onPack = false, float sunk = 0.012f, bool outer = false, int digTool = -1, EliteKind elite = EliteKind.None)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[Kit] No model for " + label);
                return;
            }

            GameObject piece = Object.Instantiate(prefab);
            piece.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(turn));
            piece.transform.localScale = Vector3.one * scale;
            MeshFilter[] all = piece.GetComponentsInChildren<MeshFilter>();
            MeshFilter[] fine = all.Where(m => m.name.Contains("LOD0")).ToArray();
            Vector3[] points = (fine.Length > 0 ? fine : all).SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
            Vector3 aside = Vector3.Cross(Vector3.up, outward).normalized;
            float Middle(Vector3 axis) => (points.Min(p => Vector3.Dot(p, axis)) + points.Max(p => Vector3.Dot(p, axis))) * 0.5f;
            float face = outer ? points.Max(p => Vector3.Dot(p, outward)) : points.Min(p => Vector3.Dot(p, outward)) + sunk;
            Vector3 where = point - aside * Middle(aside) - Vector3.up * Middle(Vector3.up) - outward * face;
            items.Add(new SoldierKit.Item
            {
                name = label,
                prefab = prefab,
                classes = classes,
                oneIn = oneIn,
                onPack = onPack,
                digTool = digTool,
                elite = elite,
                bone = boneId,
                position = bone.InverseTransformPoint(where),
                euler = (Quaternion.Inverse(bone.rotation) * piece.transform.rotation).eulerAngles,
                scale = scale / Mathf.Max(0.0001f, bone.lossyScale.x)
            });
            Object.DestroyImmediate(piece);
        }

        void OnBelt(string label, GameObject prefab, float degrees, float drop, Vector3 turn, float scale, PlayerClass[] classes, int oneIn = 1)
        {
            Hang(label, prefab, hips, HumanBodyBones.Hips, Skin(degrees, belt - Mathf.Min(drop, 0.06f)) + Vector3.down * Mathf.Max(0f, drop - 0.06f),
                Quaternion.Euler(0f, degrees, 0f) * Vector3.forward, turn, scale, classes, oneIn);
        }

        GameObject Prop(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Props/" + name + ".prefab");
        GameObject Arm(string name) => OrFinished(Ww1 + "Weapons/" + name + ".prefab");
        bool allied = team == Team.AlliedPowers;
        PlayerClass[] only(params PlayerClass[] who) => who;

        // Everyone; the gunner's further round, clear of his pouches.
        OnBelt("Water bottle", Prop("Prop_Flask_02"), 138f, 0.07f, Vector3.zero, 0.8f,
            only(PlayerClass.Assault, PlayerClass.Medic, PlayerClass.Scout, PlayerClass.Engineer, PlayerClass.Officer));
        OnBelt("Water bottle", Prop("Prop_Flask_02"), 96f, 0.08f, Vector3.zero, 0.8f, only(PlayerClass.Support));

        // More pouches. A second row above the front ones for the men who
        // shoot the most (the pack's own set again, a hand higher), and
        // single ones round the belt wherever a class has room: clear of the
        // holster (right front) and of what it carries below.
        GameObject pouchSet = AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Characters/Cha_Soldier_" + tag + "_Pouch_01.prefab");
        GameObject pouch = SinglePouch(tag, pouchSet);
        const float row = 0.082f;
        float slope = Skin(0f, belt + row).z - Skin(0f, belt).z;
        Hang("Upper pouches", pouchSet, hips, HumanBodyBones.Hips, new Vector3(pouches.center.x, belt + row, pouches.max.z + slope), Vector3.forward,
            Vector3.zero, 1f, only(PlayerClass.Assault, PlayerClass.Support, PlayerClass.Engineer), outer: true);

        void Pouches(PlayerClass who, params float[] degrees)
        {
            foreach (float at in degrees)
            {
                OnBelt("Pouch", pouch, at, 0f, Vector3.zero, 1f, only(who));
            }
        }

        Pouches(PlayerClass.Assault, 176f);
        Pouches(PlayerClass.Medic, 100f, -136f);
        Pouches(PlayerClass.Scout, -92f, -118f, 176f);
        Pouches(PlayerClass.Engineer, -132f);
        Pouches(PlayerClass.Officer, 176f, -152f);

        // Assault: two more grenades and a knife. Mills bombs hang by the
        // lever; stick grenades go through the belt, head up.
        GameObject grenade = Arm(allied ? "Wep_Grenade_Mills_01" : "Wep_Grenade_Stielhandgranate_01");
        OnBelt("Grenade", grenade, -100f, allied ? 0.05f : 0.01f, Vector3.zero, 0.9f, only(PlayerClass.Assault));
        OnBelt("Grenade", grenade, -124f, allied ? 0.05f : 0.01f, Vector3.zero, 0.9f, only(PlayerClass.Assault));
        OnBelt("Knife", Arm("Wep_Melee_Knife_03"), -152f, 0.12f, new Vector3(0f, 90f, 180f), 0.8f, only(PlayerClass.Assault, PlayerClass.Scout));

        // Medic: first aid kits on the belt.
        GameObject firstAid = Equipment("MedBox_Shut");
        OnBelt("First aid kit", firstAid, -98f, 0.06f, Vector3.zero, 0.33f, only(PlayerClass.Medic));
        OnBelt("First aid kit", firstAid, 180f, 0.06f, Vector3.zero, 0.33f, only(PlayerClass.Medic));

        // Support: a second set of cartridge pouches, round the back of the
        // belt (made to go round the front, so by their outer face).
        Hang("Ammo pouches", pouchSet, hips, HumanBodyBones.Hips,
            Skin(180f, belt) + Vector3.back * 0.05f, Vector3.back, Vector3.zero, 1.08f, only(PlayerClass.Support), outer: true);

        // Engineer: his toolbox strapped under the pack, as wide as it is.
        GameObject tools = Equipment("Toolbox");
        GameObject box = Object.Instantiate(tools);
        Bounds boxSize = box.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        Object.DestroyImmediate(box);
        bool longWays = boxSize.size.z > boxSize.size.x;
        float boxScale = 0.3f / Mathf.Max(boxSize.size.x, boxSize.size.z);
        Hang("Toolbox", tools, chest, HumanBodyBones.Chest, new Vector3(0f, packLow - boxSize.size.y * boxScale * 0.5f + 0.012f, packOut + 0.01f), Vector3.back,
            new Vector3(0f, longWays ? 90f : 0f, 0f), boxScale, only(PlayerClass.Engineer), onPack: true, outer: true);
        Debug.Log("[Kit] toolbox model " + boxSize.size.ToString("0.00") + " at x" + boxScale.ToString("0.00"));

        // Engineer: whichever he digs with on the pack, an axe in the belt.
        Hang("Shovel", Arm(allied ? "Wep_Melee_Shovel_01" : "Wep_Melee_Shovel_02"), chest, HumanBodyBones.Chest,
            new Vector3(0f, packLow + 0.2f, packOut), Vector3.back, Vector3.zero, 0.9f, only(PlayerClass.Engineer), onPack: true, digTool: (int)DigTool.Shovel);
        Hang("Pickaxe", Arm("Wep_Melee_Pickaxe_01"), chest, HumanBodyBones.Chest,
            new Vector3(0f, packLow + 0.2f, packOut), Vector3.back, new Vector3(0f, 90f, 0f), 0.75f, only(PlayerClass.Engineer), onPack: true, digTool: (int)DigTool.Pickaxe);
        OnBelt("Axe", Equipment("Axe"), -106f, 0.13f, Quaternion.LookRotation(Vector3.up, Vector3.right).eulerAngles, 0.72f, only(PlayerClass.Engineer));

        // Scout and officer: their side's field glasses on the chest. Officer:
        // a leather satchel.
        Hang("Field glasses", Equipment(allied ? "Glasses_Eng" : "Glasses_Ger"), chest, HumanBodyBones.Chest, Skin(0f, chest.position.y - 0.02f), Vector3.forward,
            new Vector3(-90f, 0f, 0f), 1.25f, only(PlayerClass.Scout, PlayerClass.Officer));

        // Its strap reaches in towards him: placed by the bag's outer face.
        Vector3 hip = Quaternion.Euler(0f, -100f, 0f) * Vector3.forward;
        Hang("Satchel", Satchel(), hips, HumanBodyBones.Hips, Skin(-100f, belt - 0.06f) + hip * 0.075f + Vector3.down * 0.03f, hip,
            Vector3.zero, 0.62f, only(PlayerClass.Officer), outer: true, digTool: (int)DigTool.Shovel); // his scabbard hangs there

        // Some packs have a tin mug on them.
        Hang("Tin mug", Prop("Prop_Cup_01"), chest, HumanBodyBones.Chest, new Vector3(packSide, packLow + 0.1f, (packOut + back) * 0.5f), Vector3.right,
            new Vector3(0f, 0f, 0f), 0.62f, only(), 3, true);

        // The elites: the Wex tank where the pack was, the rest made round his body.
        Hang("Tank", EliteThing("WexTank"), chest, HumanBodyBones.Chest, Skin(180f, chest.position.y) + Vector3.back * 0.03f, Vector3.back, new Vector3(0f, 180f, 0f), 1f, only(), onPack: true, elite: EliteKind.FlameTrooper);
        items.AddRange(EliteWear(team, tag, man, animator, belt));

        side.elites = items.Where(i => i.elite != EliteKind.None).ToArray();
        items.RemoveAll(i => i.elite != EliteKind.None);
        side.items = items.ToArray();
        Debug.Log("[Kit] " + team + ": pack depth " + side.packDepth.ToString("0.000") + ", belt at " + belt.ToString("0.00") + " m, pack from "
            + packLow.ToString("0.00") + " m, " + items.Count + " things to carry");
        Object.DestroyImmediate(baked);
        Object.DestroyImmediate(pack);
        Object.DestroyImmediate(man);
        return side;
    }

    // Only the British kit has the satchel; the officer of either side gets it.
    private static GameObject Satchel()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Characters/Chr_Attach_Eng_Backpack_02.prefab");
    }

    // One pouch cut out of the pack's set of six (they come as one mesh):
    // the middle one on his right with its button and strap, turned to face
    // +z round its own middle. Assets/Prefabs/Equipment/Pouch_<tag>.prefab.
    private static GameObject SinglePouch(string tag, GameObject set)
    {
        MeshFilter source = set.GetComponentsInChildren<MeshFilter>().First(m => m.name.Contains("LOD0"));
        Mesh mesh = source.sharedMesh;
        Matrix4x4 toSet = set.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
        Vector3[] at = mesh.vertices.Select(v => toSet.MultiplyPoint3x4(v)).ToArray();
        Vector3[] normals = mesh.normals.Select(n => toSet.MultiplyVector(n).normalized).ToArray();
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.triangles;

        // Pieces that hang together (vertices at one spot count as one).
        var spots = new Dictionary<Vector3Int, int>();
        int[] piece = new int[at.Length];

        for (int i = 0; i < at.Length; i++)
        {
            Vector3Int spot = Vector3Int.RoundToInt(at[i] * 20000f);

            if (!spots.TryGetValue(spot, out int first))
            {
                spots[spot] = first = i;
            }

            piece[i] = first;
        }

        int Root(int i)
        {
            while (piece[i] != i)
            {
                i = piece[i] = piece[piece[i]];
            }

            return i;
        }

        for (int i = 0; i < triangles.Length; i += 3)
        {
            piece[Root(triangles[i + 1])] = Root(triangles[i]);
            piece[Root(triangles[i + 2])] = Root(triangles[i]);
        }

        var pieces = Enumerable.Range(0, at.Length).GroupBy(Root).Select(g =>
        {
            var box = new Bounds(at[g.First()], Vector3.zero);

            foreach (int i in g)
            {
                box.Encapsulate(at[i]);
            }

            return (root: g.Key, box, volume: box.size.x * box.size.y * box.size.z);
        }).OrderByDescending(p => p.volume).ToList();

        // The three pouches on his right, front to back: the middle one.
        var right = pieces.Where(p => p.box.center.x > 0f).Take(3).OrderBy(p => Mathf.Atan2(p.box.center.x, p.box.center.z)).ToList();
        var chosen = right[1];
        Bounds round = chosen.box;
        round.Expand(0.012f);
        var parts = new HashSet<int>(pieces.Where(p => p.root == chosen.root || (round.Contains(p.box.center) && p.volume < chosen.volume * 0.6f)).Select(p => p.root));
        Debug.Log("[Kit] pouch set " + tag + ": " + pieces.Count + " pieces, biggest " + string.Join(" ", pieces.Take(8).Select(p => p.box.center.ToString("0.000") + "x" + p.box.size.ToString("0.000")))
            + "; took " + parts.Count);

        // Facing: thinnest from front to back, away from him.
        int[] used = Enumerable.Range(0, at.Length).Where(i => parts.Contains(Root(i))).ToArray();
        float best = float.MaxValue, turn = 0f;

        for (float degrees = 0f; degrees < 180f; degrees += 2f)
        {
            Vector3 way = Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;
            float depth = used.Max(i => Vector3.Dot(at[i], way)) - used.Min(i => Vector3.Dot(at[i], way));

            if (depth < best)
            {
                best = depth;
                turn = degrees;
            }
        }

        if (Vector3.Dot(Quaternion.Euler(0f, turn, 0f) * Vector3.forward, new Vector3(chosen.box.center.x, 0f, Mathf.Max(0f, chosen.box.center.z))) < 0f)
        {
            turn += 180f;
        }

        Quaternion back = Quaternion.Euler(0f, -turn, 0f);
        var index = new Dictionary<int, int>();

        foreach (int i in used)
        {
            index[i] = index.Count;
        }

        const string folder = "Assets/Prefabs/Equipment/";
        Mesh single = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "Pouch_" + tag + ".asset");
        bool isNew = single == null;
        single = isNew ? new Mesh() : single;
        single.Clear();
        single.name = "Pouch_" + tag;
        single.vertices = used.Select(i => back * (at[i] - chosen.box.center)).ToArray();
        single.normals = used.Select(i => back * normals[i]).ToArray();
        single.uv = used.Select(i => uv[i]).ToArray();
        single.triangles = Enumerable.Range(0, triangles.Length / 3).Where(t => index.ContainsKey(triangles[t * 3]))
            .SelectMany(t => new[] { index[triangles[t * 3]], index[triangles[t * 3 + 1]], index[triangles[t * 3 + 2]] }).ToArray();
        single.RecalculateBounds();
        single.RecalculateTangents();

        if (isNew)
        {
            AssetDatabase.CreateAsset(single, folder + "Pouch_" + tag + ".asset");
        }
        else
        {
            EditorUtility.SetDirty(single);
        }

        var root = new GameObject("Pouch_" + tag);
        var model = new GameObject("Pouch_LOD0", typeof(MeshFilter), typeof(MeshRenderer));
        model.transform.SetParent(root.transform, false);
        model.GetComponent<MeshFilter>().sharedMesh = single;
        model.GetComponent<MeshRenderer>().sharedMaterial = source.GetComponent<MeshRenderer>().sharedMaterial;
        root.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.01f, new Renderer[] { model.GetComponent<MeshRenderer>() }) });
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, folder + "Pouch_" + tag + ".prefab");
        Object.DestroyImmediate(root);
        return saved;
    }
    private static void KitPreviews()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var log = new StringBuilder();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(20f, 0.02f, 12f);
        floor.transform.position = new Vector3(0f, -0.01f, 0f);

        // One of each class; the last with a grenade out (rifle slung).
        PlayerClass[] classes = { PlayerClass.Officer, PlayerClass.Assault, PlayerClass.Medic, PlayerClass.Scout, PlayerClass.Support, PlayerClass.Engineer };
        WeaponId[] guns = { WeaponId.Pistol, WeaponId.SemiAutoRifle, WeaponId.Pistol, WeaponId.ScopedBoltAction, WeaponId.Lmg, WeaponId.BoltAction };
        var men = new List<Soldier>();
        float x = -2.5f;

        for (int row = 0; row < 2; row++)
        {
            Team team = row == 0 ? Team.AlliedPowers : Team.CentralPowers;

            for (int i = 0; i < classes.Length; i++)
            {
                // The first seed that gives the kind of man wanted here.
                SoldierLooks looks = default;

                for (int seed = 1 + i * 100; seed < 5000; seed++)
                {
                    looks = SoldierLookRules.Get(classes[i], seed, true);

                    if (looks.Pack == (i == 5))
                    {
                        break;
                    }
                }

                // The British engineer with a pickaxe, the German with a shovel.
                looks.Tool = row == 0 ? DigTool.Pickaxe : DigTool.Shovel;
                Soldier man = Soldier.Spawn(row == 0 ? AlliedSoldier : CentralSoldier, controller, avatar, log);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, looks, man.driver);

                // Two of each side with their gas masks on.
                if (i % 3 == 1)
                {
                    SoldierKit.FitMask(man.root, helmet, team, man.root, () => true);
                    man.root.GetComponent<WornMask>().mask.SetActive(true);
                }

                man.driver.SetPrimary(visuals.GetWorld(guns[i], team));
                man.driver.SetItem(2, visuals.GetItem("Grenade.Frag"));
                man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, i == 5 ? HeldStance.Grenade : guns[i] == WeaponId.Pistol ? HeldStance.Pistol : HeldStance.Rifle, i == 5 ? 2 : 1);
                man.root.transform.position += new Vector3(x + i * 1f, 0f, row * -40f);

                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.forceMatrixRecalculationPerRender = true;
                }

                men.Add(man);
            }
        }

        const int width = 1500, height = 560;
        var target = new RenderTexture(width, height, 24);
        var sheet = new Texture2D(width, height * 4, TextureFormat.RGB24, false);
        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.targetTexture = target;
        camera.fieldOfView = 24f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.62f, 0.68f, 0.72f);

        for (int view = 0; view < 4; view++)
        {
            float z = view / 2 * -40f;
            floor.transform.position = new Vector3(0f, -0.01f, z);
            bool behind = view % 2 == 1;
            camera.transform.position = new Vector3(behind ? -1.6f : 1.2f, 1.7f, z + (behind ? -5.6f : 5.6f));
            camera.transform.LookAt(new Vector3(0f, 0.95f, z));
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, width, height), 0, (3 - view) * height);
        }

        sheet.Apply();
        Directory.CreateDirectory("Builds/soldier-shots");
        File.WriteAllBytes("Builds/soldier-shots/kit.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
    }
}
