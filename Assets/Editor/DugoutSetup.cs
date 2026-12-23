using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The model of the dugout (DugoutRules), put together from the pack's own pieces after a
// picture the user sent: a timber doorway in a wall of sandbags with a sheet of iron over
// it, a company's name and a cloth that ends at the knee; behind it stairs between boards
// down to a room under the ground, and earth heaped over the stairs.
// Prefabs/Trench/Dugout_01; delete it and run this again to have it made anew.
// Batch: DugoutSetup.RunFromCommandLine.
public static class DugoutSetup
{
    private const string Folder = "Assets/Prefabs/Trench", Name = "Dugout_01", Props = "Assets/Stylized World War 1 - Western front/Prefabs/Props/";
    private const float Room = DugoutRules.RoomHalf, From = DugoutRules.RoomFrom, To = DugoutRules.RoomTo, Low = -DugoutRules.Down, Top = DugoutRules.RoomTall - DugoutRules.Down,
        Door = DugoutRules.DoorHalf, Stair = DugoutRules.StairHalf, Head = DugoutRules.StairFrom;

    [MenuItem("Tools/Wire and Warfare/Set Up Dugout")]
    public static void SetUp()
    {
        FortificationVisuals visuals = AssetDatabase.LoadAssetAtPath<FortificationVisuals>("Assets/Resources/FortificationVisuals.asset");
        visuals.dugout = Make();
        visuals.dugoutSolid = Solid();
        visuals.rubbleSolid = new[]
        {
            Box(-Door - 0.03f, -0.6f, 0.05f, Door + 0.03f, DugoutRules.DoorTall + 0.05f, 1.1f), Box(-Door + 0.06f, 0f, -0.18f, Door - 0.06f, 0.78f, 0.06f), Box(-Door + 0.1f, 0f, -0.38f, Door - 0.1f, 0.36f, -0.17f)
        };
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
    }

    public static void RunFromCommandLine()
    {
        SetUp();
        EditorApplication.Exit(0);
    }

    private static Bounds Box(float x, float y, float z, float toX, float toY, float toZ)
    {
        var box = new Bounds();
        box.SetMinMax(new Vector3(x, y, z), new Vector3(toX, toY, toZ));
        return box;
    }

    // A little less than is seen, but for the floors and where two of them meet. The sill
    // reaches out as far as the ground may be open for the stairs.
    private const float Over = Top + 0.39f;

    private static Bounds[] Solid()
    {
        const float side = DugoutRules.FrontHalf - 0.03f, face = 0.2f, top = 2.4f;
        return new[]
        {
            Box(-side, -0.3f, -face, -Door - 0.02f, top, face), Box(Door + 0.02f, -0.3f, -face, side, top, face), Box(-Door - 0.02f, DugoutRules.DoorTall + 0.02f, -face, Door + 0.02f, top, face),
            Box(-side, -0.25f, -0.6f, side, 0.05f, Head + 0.04f),
            Box(-Room, Low - 0.2f, From - 0.05f, Room, Low + 0.05f, To + 0.05f),
            Box(-Room - 0.35f, Low, From, -Room, Over, To + 0.35f), Box(Room, Low, From, Room + 0.35f, Over, To + 0.35f), Box(-Room, Low, To, Room, Over, To + 0.35f),
            Box(-Room, Low, From - 0.3f, -Stair - 0.03f, Over, From), Box(Stair + 0.03f, Low, From - 0.3f, Room, Over, From),
            // Over the rafters, which nobody bumps into (the user's wish), and where it meets the stairs.
            Box(-Room - 0.3f, Top + 0.29f, From + 0.02f, Room + 0.3f, Over, To + 0.3f),
            Box(-Stair - 0.1f, DugoutRules.Ceiling(From - 0.001f) + 0.01f, From - 0.08f, Stair + 0.1f, Over, From + 0.03f)
        };
    }

    // ---- The parts ----

    private const int Levels = 3;

    // By level and material.
    private static readonly Dictionary<Material, List<CombineInstance>>[] parts = new Dictionary<Material, List<CombineInstance>>[Levels];

    private static void Add(int level, Material paint, CombineInstance part)
    {
        if (!parts[level].TryGetValue(paint, out List<CombineInstance> list)) parts[level][paint] = list = new List<CombineInstance>();
        list.Add(part);
    }

    // One of the pack's pieces as big as wanted, its middle there. last: the coarsest
    // level it is still seen in.
    private static void Put(GameObject piece, Vector3 middle, Quaternion turn, Vector3 size, int last)
    {
        Bounds own = FortificationManager.SizeOf(piece.transform);
        var scale = new Vector3(size.x / own.size.x, size.y / own.size.y, size.z / own.size.z);
        Matrix4x4 at = Matrix4x4.TRS(middle, turn, scale) * Matrix4x4.Translate(-own.center) * Matrix4x4.Scale(piece.transform.localScale) * piece.transform.worldToLocalMatrix;
        LODGroup group = piece.GetComponentInChildren<LODGroup>();
        LOD[] levels = group != null ? group.GetLODs() : null;

        for (int level = 0; level <= last; level++)
        {
            IEnumerable<Renderer> seen = levels != null ? levels[Mathf.Min(level == 0 ? 0 : level + 1, levels.Length - 1)].renderers : piece.GetComponentsInChildren<Renderer>();

            foreach (Renderer part in seen)
            {
                Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;

                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    Add(level, part.sharedMaterials[Mathf.Min(sub, part.sharedMaterials.Length - 1)],
                        new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = at * part.transform.localToWorldMatrix });
                }
            }
        }
    }

    private static GameObject Prop(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Props + name + ".prefab");
    private static GameObject Kit(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + ".prefab");

    private static GameObject Make()
    {
        const string path = Folder + "/" + Name + ".prefab", meshes = Folder + "/" + Name + ".asset";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;

        for (int i = 0; i < Levels; i++) parts[i] = new Dictionary<Material, List<CombineInstance>>();
        var random = new System.Random(1916);
        float Off(float most) => ((float)random.NextDouble() * 2f - 1f) * most;
        GameObject boards = Kit("Trench_Timber_01"), sheet = Prop("Prop_Iron_Sheet_04"), planks = Prop("Prop_Trench_Planks_02");
        GameObject[] bags = { Prop("Prop_Sandbag_Singles_01"), Prop("Prop_Sandbag_Singles_02") };
        Vector3 boardSize = FortificationManager.SizeOf(boards.transform).size;

        // The room: boards round it, a floor of planks, beams overhead with iron on them.
        float thick = boardSize.z * 0.5f, tall = Top - Low + 0.12f, high = Low + tall * 0.5f, middle = (From + To) * 0.5f;
        var lining = new Vector3(To - From + 0.1f, tall, boardSize.z);
        Put(boards, new Vector3(0f, high, To + thick), Quaternion.identity, new Vector3(Room * 2f + 0.2f, tall, boardSize.z), 1);
        Put(boards, new Vector3(-Room - thick, high, middle), Quaternion.Euler(0f, 90f, 0f), lining, 1);
        Put(boards, new Vector3(Room + thick, high, middle), Quaternion.Euler(0f, -90f, 0f), lining, 1);

        for (int i = 0; i < 2; i++)
        {
            Bounds plank = FortificationManager.SizeOf(planks.transform);
            bool lengthways = plank.size.z > plank.size.x;
            var size = lengthways ? new Vector3(Room, 0.09f, To - From + 0.05f) : new Vector3(To - From + 0.05f, 0.09f, Room);
            Put(planks, new Vector3((i - 0.5f) * Room, Low + 0.015f, middle), Quaternion.Euler(0f, lengthways ? 0f : 90f, 0f), size, 1);
        }

        // Of squared timber, no two pieces alike: beams, stairs, boards on both sides of
        // them and over them, the sill.
        var beams = new List<Bounds>();

        for (int i = 0; i < 5; i++)
        {
            float z = From + 0.27f + i * 0.57f + Off(0.03f), wide = 0.15f + Off(0.015f);
            beams.Add(Box(-Room - 0.1f, Top - 0.12f + Off(0.015f), z - wide, Room + 0.1f, Top + 0.22f, z + wide));
        }

        beams.Add(Box(-Stair - 0.14f, Top - 0.1f, From - 0.2f, Stair + 0.14f, Top + 0.17f, From + 0.05f));
        // Beside the foot of the stairs: boards on end.
        for (float x = Stair + 0.09f; x < Room; x += 0.19f)
        {
            float till = Mathf.Min(x + 0.182f, Room + 0.03f);
            foreach (float side in new[] { -1f, 1f }) beams.Add(Box(Mathf.Min(side * x, side * till), Low - 0.05f, From - 0.09f, Mathf.Max(side * x, side * till), Top + 0.08f, From - 0.01f + Off(0.01f)));
        }

        const float tread = (DugoutRules.StairTo - DugoutRules.StairFrom) / DugoutRules.Steps, rise = DugoutRules.Down / DugoutRules.Steps;

        for (int i = 0; i < DugoutRules.Steps; i++)
        {
            float z = Head + i * tread, y = 0.05f - (i + 1) * rise;
            if (i < DugoutRules.Steps - 1) beams.Add(Box(-Stair, y - 0.06f, z - 0.01f, Stair, y + Off(0.006f), z + tread + 0.015f));
            beams.Add(Box(-Stair, y - 0.05f, z - 0.035f, Stair, y + rise - 0.055f, z - 0.005f));
        }

        for (float z = 0.21f; z < From - 0.05f; z += 0.236f)
        {
            float till = Mathf.Min(z + 0.228f, From);

            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * (Stair + 0.005f + Off(0.009f)), b = side * (Stair + 0.09f);
                beams.Add(Box(Mathf.Min(a, b), DugoutRules.Floor(till) - 0.25f, z, Mathf.Max(a, b), DugoutRules.Ceiling(z) + 0.06f, till));
            }

            float over = DugoutRules.Ceiling((z + till) * 0.5f) - 0.02f + Off(0.008f);
            beams.Add(Box(-Stair - 0.09f, over, z, Stair + 0.09f, over + 0.1f, till));
        }

        for (int i = 0; i < 5; i++)
        {
            beams.Add(Box(-1.44f + Off(0.03f), -0.03f, -0.59f + i * 0.116f, 1.44f + Off(0.03f), 0.04f + Off(0.006f), -0.59f + i * 0.116f + 0.109f));
        }

        beams.Add(Box(-Stair, -0.03f, 0.1f, Stair, 0.045f, Head));
        Bounds iron = FortificationManager.SizeOf(sheet.transform);
        Put(sheet, new Vector3(0f, Top + 0.26f, middle), Quaternion.identity, new Vector3(3.5f, Mathf.Min(0.12f, iron.size.y), To - From + 0.3f), 0);

        // The front: sandbags either side of the door and over it, dark in between.
        const float row = 0.158f, deep = 0.48f;
        const int rows = 15;
        float end = DugoutRules.FrontHalf, pillar = end - Door - 0.13f;
        var core = new List<Bounds>();

        void Bag(float x, float y, float along, bool across)
        {
            GameObject bag = bags[random.Next(2)];
            Bounds own = FortificationManager.SizeOf(bag.transform);
            bool longX = own.size.x >= own.size.z;
            float turn = (across == longX ? 90f : 0f) + (random.Next(2) == 0 ? 180f : 0f) + Off(2.5f);
            var size = longX ? new Vector3(across ? deep : along, row * 1.4f, across ? along : deep) : new Vector3(across ? along : deep, row * 1.4f, across ? deep : along);
            Put(bag, new Vector3(x + Off(0.006f), y + row * 0.5f, Off(0.012f)), Quaternion.Euler(0f, turn, Off(1f)), size, 2);
        }

        for (int r = 0; r < rows; r++)
        {
            float y = r * row;

            if (y > DugoutRules.DoorTall + 0.05f)
            {
                // Right across, over the lintel.
                const int five = 5;
                float one = end * 2f / five;
                bool shifted = r % 2 == 0;
                if (shifted) { Bag(-end + one * 0.25f, y, one * 0.55f, true); Bag(end - one * 0.25f, y, one * 0.55f, true); }
                for (int i = 0; i < (shifted ? five - 1 : five); i++) Bag(-end + one * (i + (shifted ? 1f : 0.5f)), y, one * 1.1f, false);
                core.Add(Box(-end + 0.1f, y - 0.04f, -0.12f, end - 0.1f, y + row * (r == rows - 1 ? 0.3f : 0.7f), 0.12f));
                continue;
            }

            foreach (float side in new[] { -1f, 1f })
            {
                // One lengthways and one across, by turns.
                float whole = pillar * 0.64f, half = pillar - whole, outer = side * end;
                bool first = r % 2 == 0;
                Bag(outer - side * (first ? whole * 0.5f : whole + half * 0.5f), y, (first ? whole : half) * 1.09f, !first);
                Bag(outer - side * (first ? whole + half * 0.5f : half * 0.5f), y, half * 1.09f, true);
                if (!first) Bag(outer - side * (half + (pillar - half) * 0.5f), y, (pillar - half) * 1.06f, false);
                float a = outer - side * 0.09f, b = outer - side * (pillar - 0.06f);
                core.Add(Box(Mathf.Min(a, b), y - 0.05f, -0.12f, Mathf.Max(a, b), y + row * 0.72f, 0.12f));
            }
        }

        Renderer bagSkin = bags[0].GetComponentInChildren<LODGroup>().GetLODs()[0].renderers[0], woodSkin = boards.GetComponentInChildren<Renderer>();
        for (int i = 0; i < Levels; i++) Add(i, bagSkin.sharedMaterial, new CombineInstance { mesh = TrenchKitSetup.Core(core, bagSkin.GetComponent<MeshFilter>().sharedMesh.uv[0]), transform = Matrix4x4.identity });

        // The door's frame, of squared timber, and the board for its name.
        var timber = new List<Bounds>
        {
            Box(-Door - 0.15f, 0f, -0.17f, -Door, DugoutRules.DoorTall + 0.02f, 0.3f), Box(Door, 0f, -0.17f, Door + 0.15f, DugoutRules.DoorTall + 0.02f, 0.3f),
            // The board for its name (DugoutFittings paints it).
            Box(-0.56f, DugoutRules.DoorTall - 0.03f, -0.285f, 0.56f, DugoutRules.DoorTall + 0.14f, -0.2f),
            Box(-Door - 0.36f, DugoutRules.DoorTall, -0.21f, Door + 0.36f, DugoutRules.DoorTall + 0.17f, 0.33f), Box(-Door, -0.05f, -0.15f, Door, 0.07f, 0.12f)
        };
        Vector2 wood = Darkest(woodSkin.GetComponent<MeshFilter>().sharedMesh, woodSkin.sharedMaterial);
        timber.AddRange(beams);
        for (int i = 0; i < Levels; i++) Add(i, woodSkin.sharedMaterial, new CombineInstance { mesh = TrenchKitSetup.Core(timber, wood), transform = Matrix4x4.identity });

        // The iron over the door, bent a little down in front, and a few bags to hold it.
        Put(sheet, new Vector3(0f, 2.46f, -0.2f), Quaternion.Euler(-7f, 0f, 0f), new Vector3(1.9f, 0.09f, 0.72f), 2);

        // Something of the men who live in it, on the walls and out of the way.
        Put(Prop("Prop_Map_01"), new Vector3(-0.45f, Low + 1.45f, To - 0.03f), Quaternion.Euler(-90f, 0f, 0f), Flat(Prop("Prop_Map_01"), 0.8f), 0);
        Vector3 lantern = new Vector3(0.85f, Low + 1.52f, To - 0.17f);
        Put(Prop("Prop_Lantern_02"), lantern, Quaternion.identity, FortificationManager.SizeOf(Prop("Prop_Lantern_02").transform).size, 0);
        Vector3 bench = FortificationManager.SizeOf(Prop("Prop_Bench_01").transform).size;
        bool benchX = bench.x > bench.z;
        Put(Prop("Prop_Bench_01"), new Vector3(0f, Low + 0.27f, To - 0.17f), Quaternion.Euler(0f, benchX ? 0f : 90f, 0f), benchX ? new Vector3(1.9f, 0.44f, 0.3f) : new Vector3(0.3f, 0.44f, 1.9f), 0);

        // The earth.
        Material dirt = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Trench Earth.mat");
        Material thrownUp = EarthPaint();
        Mesh heap = Heap(), solid = StairsAndEarth();
        for (int i = 0; i < Levels; i++) Add(i, thrownUp, new CombineInstance { mesh = heap, transform = Matrix4x4.identity });
        for (int i = 0; i < 2; i++) Add(i, dirt, new CombineInstance { mesh = Behind(), transform = Matrix4x4.identity });

        var root = new GameObject(Name);
        Renderer[] cloth = { Cloth(root.transform, -1f), Cloth(root.transform, 1f) };
        LODGroup lodGroup = root.AddComponent<LODGroup>();
        var lods = new LOD[Levels];
        float[] until = { 0.3f, 0.12f, 0.012f };
        AssetDatabase.DeleteAsset(meshes);
        string counts = "";
        solid.name = Name + "_Solid";
        AssetDatabase.CreateAsset(solid, meshes);
        foreach (Renderer half in cloth) AssetDatabase.AddObjectToAsset(half.GetComponent<MeshFilter>().sharedMesh, meshes);

        for (int i = 0; i < Levels; i++)
        {
            var renderers = new List<Renderer>();
            int triangles = 0;

            foreach (KeyValuePair<Material, List<CombineInstance>> skin in parts[i])
            {
                var mesh = new Mesh { name = Name + "_LOD" + i + "_" + skin.Key.name };
                mesh.CombineMeshes(skin.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, meshes);
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                part.GetComponent<MeshRenderer>().sharedMaterial = skin.Key;
                renderers.Add(part.GetComponent<MeshRenderer>());
                triangles += mesh.triangles.Length / 3;
            }

            renderers.AddRange(cloth);
            lods[i] = new LOD(until[i], renderers.ToArray());
            counts += (i > 0 ? " / " : "") + triangles;
        }

        lodGroup.SetLODs(lods);
        lodGroup.RecalculateBounds();
        new GameObject("Earth Solid", typeof(MeshCollider)).transform.SetParent(root.transform, false);
        root.transform.Find("Earth Solid").GetComponent<MeshCollider>().sharedMesh = solid;

        // One step of the way down to it on open ground: DugoutFittings lays as many as it needs.
        var step = new GameObject("Step", typeof(MeshFilter), typeof(MeshRenderer));
        step.transform.SetParent(root.transform, false);
        Mesh stepMesh = TrenchKitSetup.Core(new List<Bounds> { Box(-0.74f, -0.2f, -0.05f, 0.74f, 0f, 0f), Box(-0.7f, -0.12f, -0.33f, 0.7f, -0.012f, -0.05f) }, wood);
        stepMesh.name = Name + "_Step";
        AssetDatabase.AddObjectToAsset(stepMesh, meshes);
        step.GetComponent<MeshFilter>().sharedMesh = stepMesh;
        step.GetComponent<MeshRenderer>().sharedMaterial = woodSkin.sharedMaterial;
        step.SetActive(false);

        // And a clod: DugoutFittings strews them where the heap runs out into the ground.
        var clod = new GameObject("Clod", typeof(MeshFilter), typeof(MeshRenderer));
        clod.transform.SetParent(root.transform, false);
        Mesh clodMesh = Clod(5);
        AssetDatabase.AddObjectToAsset(clodMesh, meshes);
        clod.GetComponent<MeshFilter>().sharedMesh = clodMesh;
        clod.GetComponent<MeshRenderer>().sharedMaterial = thrownUp;
        clod.SetActive(false);

        Rubble(root.transform, meshes, thrownUp, dirt, woodSkin.sharedMaterial, wood, bags, sheet);

        // Lit once it is finished (DugoutFittings).
        var flame = new GameObject("Flame");
        flame.transform.SetParent(root.transform, false);
        flame.transform.localPosition = lantern + new Vector3(0f, 0f, -0.12f);
        Light light = flame.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.42f);
        light.range = 4.5f;
        light.intensity = 1.8f;
        light.shadows = LightShadows.None;
        flame.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
        flame.AddComponent<LanternGlow>();
        flame.SetActive(false);
        AssetDatabase.SaveAssets();
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[Dugout] Made " + Name + ": " + counts + " triangles, " + FortificationManager.SizeOf(made.transform).min.ToString("0.00") + " to " + FortificationManager.SizeOf(made.transform).max.ToString("0.00"));
        return made;
    }

    // What fills its doorway once it has been blown up (FortificationStructure.ShowRubble):
    // earth that has come down, timbers broken across it, bags, a sheet of iron. Solid from
    // sill to lintel, a little less than is seen (rubbleSolid).
    private static void Rubble(Transform root, string meshes, Material thrownUp, Material dirt, Material timber, Vector2 wood, GameObject[] bags, GameObject sheet)
    {
        var rubble = new GameObject(FortificationStructure.RubbleName);
        rubble.transform.SetParent(root, false);
        parts[0] = new Dictionary<Material, List<CombineInstance>>();
        var random = new System.Random(77);
        float Off(float most) => ((float)random.NextDouble() * 2f - 1f) * most;

        // The earth: out over the sill, up to the chest, then steeply to the lintel. Outside
        // the frame it runs out to both sides.
        const int across = 13, up = 15;
        const float tall = DugoutRules.DoorTall + 0.03f;
        var spots = new Vector3[across + 1, up + 1];

        for (int i = 0; i <= across; i++)
        {
            for (int k = 0; k <= up; k++)
            {
                float share = k / (float)up, side = i / (float)across * 2f - 1f;
                float z = share < 0.75f ? Mathf.Lerp(-0.62f, 0.1f, share / 0.75f) : Mathf.Lerp(0.1f, 0.17f, (share - 0.75f) / 0.25f);
                float y = share < 0.75f ? -0.03f + 1.33f * Mathf.Pow(share / 0.75f, 0.85f) : Mathf.Lerp(1.3f, tall, (share - 0.75f) / 0.25f);
                float outside = Mathf.Clamp01((-0.17f - z) / 0.4f), sag = side * side * outside;
                y = Mathf.Max(-0.03f, y * (1f - 0.55f * sag) + (k > 0 && k < up ? Off(0.045f) : 0f));
                spots[i, k] = new Vector3(side * Mathf.Lerp(Door + 0.06f, Door + 0.2f, outside) + (i > 0 && i < across ? Off(0.02f) : 0f), y, z + (k > 0 && k < up ? Off(0.035f) : 0f));
            }
        }

        var corners = new List<Vector3>();
        var from = new Vector3(0f, 1.6f, -4f);

        for (int i = 0; i < across; i++)
        {
            for (int k = 0; k < up; k++)
            {
                Sheet(corners, spots[i, k], spots[i, k + 1], spots[i + 1, k + 1], spots[i + 1, k], from);
            }
        }

        // Its two flanks before the frame, down to the sill.
        for (int k = 0; k < up; k++)
        {
            foreach (int i in new[] { 0, across })
            {
                Vector3 a = spots[i, k], b = spots[i, k + 1];
                if (b.z < 0f) Sheet(corners, new Vector3(a.x, -0.05f, a.z), a, b, new Vector3(b.x, -0.05f, b.z), new Vector3(a.x * 5f, 1f, a.z - 1f));
            }
        }

        Mesh earth = Flat(corners, Name + "_Rubble_Earth");
        earth.SetColors(corners.Select(p => new Color(0f, 0.75f, 0f)).ToList());
        Add(0, thrownUp, new CombineInstance { mesh = earth, transform = Matrix4x4.identity });

        // Timbers out of the frame and the stairs, broken and across each other.
        void Timber(Vector3 a, Vector3 b, float thick, float flat, float roll)
        {
            float half = (b - a).magnitude * 0.5f;
            Mesh piece = TrenchKitSetup.Core(new List<Bounds> { Box(-thick, -flat, -half, thick, flat, half) }, wood);
            Add(0, timber, new CombineInstance { mesh = piece, transform = Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(b - a) * Quaternion.Euler(0f, 0f, roll), Vector3.one) });
        }

        Timber(new Vector3(-0.52f, 0.12f, -0.42f), new Vector3(0.46f, 1.72f, 0.06f), 0.075f, 0.07f, 12f);
        Timber(new Vector3(0.6f, 0.3f, -0.34f), new Vector3(-0.42f, 1.38f, -0.02f), 0.085f, 0.06f, -20f);
        Timber(new Vector3(-0.6f, 1.74f, 0f), new Vector3(0.34f, 1.42f, -0.12f), 0.08f, 0.08f, 5f);
        Timber(new Vector3(0.12f, 0.05f, -0.56f), new Vector3(0.36f, 1.02f, -0.08f), 0.1f, 0.016f, 25f);
        Timber(new Vector3(-0.2f, 0.62f, -0.3f), new Vector3(-0.66f, 0.07f, -0.5f), 0.095f, 0.015f, -15f);
        Timber(new Vector3(0.52f, 1.05f, -0.18f), new Vector3(0.22f, 1.86f, 0.1f), 0.09f, 0.015f, 30f);

        // Bags that came down with it.
        foreach ((Vector3 at, Vector3 turn) in new[]
        {
            (new Vector3(-0.3f, 0.99f, -0.12f), new Vector3(14f, 25f, 8f)), (new Vector3(0.12f, 0.62f, -0.31f), new Vector3(25f, -15f, -6f)), (new Vector3(0.38f, 1.5f, 0.02f), new Vector3(20f, 10f, -14f)),
            (new Vector3(-0.42f, 0.16f, -0.42f), new Vector3(8f, 40f, 4f)), (new Vector3(-0.1f, 1.62f, 0.06f), new Vector3(24f, -8f, 10f)), (new Vector3(0.5f, 0.13f, -0.43f), new Vector3(6f, -35f, -5f)),
            (new Vector3(-0.08f, 0.31f, -0.44f), new Vector3(20f, 10f, 7f)), (new Vector3(-0.38f, 0.58f, -0.28f), new Vector3(28f, -22f, 9f)), (new Vector3(0.44f, 0.83f, -0.16f), new Vector3(30f, 16f, -11f)),
            (new Vector3(-0.44f, 1.32f, 0.03f), new Vector3(18f, 6f, 15f)), (new Vector3(0.4f, 1.8f, 0.08f), new Vector3(15f, -12f, 6f)), (new Vector3(0.05f, 1.16f, -0.05f), new Vector3(26f, 5f, -9f)), (new Vector3(-0.45f, 1.83f, 0.08f), new Vector3(12f, 9f, -4f))
        })
        {
            GameObject bag = bags[random.Next(2)];
            Bounds own = FortificationManager.SizeOf(bag.transform);
            bool longX = own.size.x >= own.size.z;
            Put(bag, at, Quaternion.Euler(turn) * Quaternion.Euler(0f, longX ? 0f : 90f, 0f), longX ? new Vector3(0.5f, 0.2f, 0.29f) : new Vector3(0.29f, 0.2f, 0.5f), 0);
        }

        // And clods all over it.
        Mesh lump = Clod(5);

        for (int i = 0; i < 26; i++)
        {
            Vector3 at = spots[1 + random.Next(across - 1), 1 + random.Next(up - 5)];
            float size = 0.11f + 0.1f * (float)random.NextDouble();
            Add(0, thrownUp, new CombineInstance { mesh = lump, transform = Matrix4x4.TRS(at, Quaternion.Euler(Off(30f), Off(180f), Off(30f)), new Vector3(size, size, size)) });
        }

        Put(sheet, new Vector3(0.1f, 1.2f, -0.13f), Quaternion.Euler(-58f, 18f, 9f), new Vector3(0.62f, 0.05f, 0.5f), 0);

        var skins = new List<Renderer>();
        int triangles = 0;

        foreach (KeyValuePair<Material, List<CombineInstance>> skin in parts[0])
        {
            var mesh = new Mesh { name = Name + "_Rubble_" + skin.Key.name };
            mesh.CombineMeshes(skin.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, meshes);
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(rubble.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = skin.Key;
            skins.Add(part.GetComponent<MeshRenderer>());
            triangles += mesh.triangles.Length / 3;
        }

        LODGroup group = rubble.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(0.01f, skins.ToArray()) });
        group.RecalculateBounds();

        rubble.SetActive(false);
        Debug.Log("[Dugout] Rubble: " + triangles + " triangles");
    }

    // As large as it is wide, whichever way it lies.
    private static Vector3 Flat(GameObject piece, float wide)
    {
        Vector3 size = FortificationManager.SizeOf(piece.transform).size;
        return size * (wide / Mathf.Max(size.x, size.z));
    }

    // The colour of the boards' darkest triangle: the frame is older wood than they are.
    private static Vector2 Darkest(Mesh mesh, Material paint)
    {
        Vector2[] uv = mesh.uv;
        var skin = paint.mainTexture as Texture2D;
        if (skin == null || !skin.isReadable) return uv[0];
        return uv.OrderBy(spot => skin.GetPixelBilinear(spot.x, spot.y).grayscale).First();
    }

    private static readonly float[] Bends = { 0.1f, Head, Head + 0.3f, From };

    // Four corners in turn, seen from there.
    private static void Sheet(List<Vector3> corners, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 from)
    {
        bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), from - a) < 0f;
        corners.AddRange(turned ? new[] { a, c, b, a, d, c } : new[] { a, b, c, a, c, d });
    }

    // Both sides of the stairs and what is over them, looked at from between.
    private static void RoundTheStairs(List<Vector3> corners, float half, float over)
    {
        for (int i = 0; i + 1 < Bends.Length; i++)
        {
            float z = Bends[i], to = Bends[i + 1], top = DugoutRules.Ceiling(z) + over, topTo = (i + 2 == Bends.Length ? DugoutRules.Ceiling(to - 0.001f) : DugoutRules.Ceiling(to)) + over;
            var from = new Vector3(0f, (DugoutRules.Floor(z) + top) * 0.5f, (z + to) * 0.5f);

            foreach (float side in new[] { -half, half })
            {
                Sheet(corners, new Vector3(side, Low - 0.2f, z), new Vector3(side, top, z), new Vector3(side, topTo, to), new Vector3(side, Low - 0.2f, to), from);
            }

            Sheet(corners, new Vector3(-half, top, z), new Vector3(half, top, z), new Vector3(half, topTo, to), new Vector3(-half, topTo, to), from);
        }
    }

    // The earth behind the boards, seen from inside through every gap between them.
    private static Mesh Behind()
    {
        const float side = Room + 0.2f, front = From - 0.17f, back = To + 0.2f, low = Low - 0.1f, top = Top + 0.38f, way = Stair + 0.12f;
        var corners = new List<Vector3>();
        var from = new Vector3(0f, Low + 1f, (From + To) * 0.5f);
        void Wall(float ax, float az, float bx, float bz) => Sheet(corners, new Vector3(ax, low, az), new Vector3(ax, top, az), new Vector3(bx, top, bz), new Vector3(bx, low, bz), from);
        Wall(-side, front, -side, back);
        Wall(side, front, side, back);
        Wall(-side, back, side, back);
        Wall(-side, front, -way, front);
        Wall(way, front, side, front);
        Sheet(corners, new Vector3(-side, top, front), new Vector3(-side, top, back), new Vector3(side, top, back), new Vector3(side, top, front), from);
        RoundTheStairs(corners, way, 0.14f);
        return Flat(corners, Name + "_Behind");
    }

    // What is solid and no box: the stairs as one slope, the walls and the roof over them,
    // and the earth.
    private static Mesh StairsAndEarth()
    {
        var earth = new Mesh();
        DugoutEarth.Fill(earth, null, 0.05f);
        Vector3[] points = earth.vertices;
        List<Vector3> corners = earth.triangles.Select(i => points[i]).ToList();
        Object.DestroyImmediate(earth);
        const float half = Stair + 0.02f, wide = half + 0.1f;
        RoundTheStairs(corners, half, 0f);
        Sheet(corners, new Vector3(-wide, 0.05f, Head + 0.03f), new Vector3(wide, 0.05f, Head + 0.03f), new Vector3(wide, Low + 0.05f, From), new Vector3(-wide, Low + 0.05f, From), new Vector3(0f, 1f, 1.6f));
        return Flat(corners, Name + "_Solid");
    }

    // Half of the cloth in the door, hung up at its outer corner; it ends at the knee.
    // Folds, a ragged hem, and both sides of it to be seen.
    private static Renderer Cloth(Transform root, float side)
    {
        const string paint = Folder + "/Dugout Cloth.mat";
        Material wool = AssetDatabase.LoadAssetAtPath<Material>(paint);

        if (wool == null)
        {
            wool = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.33f, 0.31f, 0.235f) };
            wool.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(wool, paint);
        }

        var random = new System.Random(side < 0f ? 5 : 9);
        float Off(float most) => ((float)random.NextDouble() * 2f - 1f) * most;
        const int folds = 9, rows = 3;
        const float wide = Door + 0.02f, high = DugoutRules.DoorTall - DugoutRules.ClothFrom;
        var spots = new Vector3[folds + 1, rows + 1];

        for (int i = 0; i <= folds; i++)
        {
            float fold = (i % 2 == 0 ? 1f : -1f) * (0.03f + Off(0.008f)), hem = Off(0.035f), aside = i == 0 || i == folds ? 0f : Off(0.012f);

            for (int k = 0; k <= rows; k++)
            {
                float down = k / (float)rows;
                spots[i, k] = new Vector3(-side * (wide * i / folds + aside), -high * down + (k == rows ? hem : 0f), fold * (0.35f + 0.65f * down));
            }
        }

        var corners = new List<Vector3>();

        for (int i = 0; i < folds; i++)
        {
            for (int k = 0; k < rows; k++)
            {
                foreach (Vector3 from in new[] { Vector3.back * 9f, Vector3.forward * 9f }) Sheet(corners, spots[i, k], spots[i + 1, k], spots[i + 1, k + 1], spots[i, k + 1], from);
            }
        }

        var half = new GameObject(side < 0f ? "Cloth Left" : "Cloth Right", typeof(MeshFilter), typeof(MeshRenderer));
        half.transform.SetParent(root, false);
        half.transform.localPosition = new Vector3(side * Door, DugoutRules.DoorTall + 0.01f, 0.02f);
        half.GetComponent<MeshFilter>().sharedMesh = Flat(corners, Name + "_" + half.name);
        half.GetComponent<MeshRenderer>().sharedMaterial = wool;
        return half.GetComponent<Renderer>();
    }

    private static Mesh Flat(List<Vector3> corners, string name)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(corners);
        mesh.SetUVs(0, corners.Select(p => new Vector2(p.x, p.z + p.y) / 5f).ToList());
        mesh.triangles = Enumerable.Range(0, corners.Count).ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    // The heap over the stairs (DugoutEarth).
    private static Mesh Heap()
    {
        var mesh = new Mesh { name = Name + "_Earth" };
        DugoutEarth.Fill(mesh, null);
        return mesh;
    }

    // A lump of earth as a spade throws it, about one metre across.
    private static Mesh Clod(int seed)
    {
        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] round =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
            new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        int[] faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        var random = new System.Random(seed);
        for (int i = 0; i < round.Length; i++) round[i] = Vector3.Scale(round[i].normalized * (0.36f + 0.2f * (float)random.NextDouble()), new Vector3(1f, 0.68f, 0.86f));
        var corners = new List<Vector3>();

        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 one = round[faces[i]], two = round[faces[i + 1]], three = round[faces[i + 2]];
            bool turned = Vector3.Dot(Vector3.Cross(two - one, three - one), one + two + three) < 0f;
            corners.AddRange(turned ? new[] { one, three, two } : new[] { one, two, three });
        }

        Mesh mesh = Flat(corners, Name + "_Clod");
        mesh.SetColors(corners.Select(p => new Color(0f, 0.6f, 0f)).ToList());
        return mesh;
    }

    // Bare earth here; a finished one gets the paint of the ground it stands on
    // (DugoutFittings, the shader says how).
    private static Material EarthPaint()
    {
        const string path = Folder + "/Dugout Earth.mat";
        Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (paint == null)
        {
            TerrainLayer dirt = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Data/Map/Map_Dirt.terrainlayer");
            paint = new Material(Shader.Find(DugoutFittings.EarthShader)) { name = "Dugout Earth" };
            paint.SetTexture("_Bare", dirt.diffuseTexture);
            paint.SetTexture("_BareNormal", dirt.normalMapTexture);
            paint.SetFloat("_BareTile", dirt.tileSize.x);
            AssetDatabase.CreateAsset(paint, path);
        }

        return paint;
    }
}
