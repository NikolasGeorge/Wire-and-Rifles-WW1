using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Wire and Warfare > Build Western Front Map
//
// Turns the Test Area into a WW1 battlefield around the existing village
// (everything already placed there stays put):
//   - terrain reshaped and painted: rolling mud, shell craters, a ridge round
//     the edge of the play area so nobody walks off the map
//   - per side, from the back: a deep spawn trench with bunkers that the
//     team spawns in, communication trenches forward, and a shallow front
//     trench (Greek-key bays) that is a capture objective. Front trenches are
//     shallow on purpose: full cover means digging them deeper
//   - barbed wire belts in front of each front trench: real gameplay wire
//     (MapFortification markers the server builds every round), open in the
//     middle lane to the village
//   - small roads from each spawn trench to the village, and a small village
//     where the old practice range stood (that range is moved into a
//     disabled "Old Practice Range (disabled)" object, not deleted)
//   - shattered woods on the west flank, a farm and sunken road on the east,
//     wrecked tanks in no-man's land, artillery camps behind the lines
//   - three objectives, letters north to south: A Allied front trench,
//     B the village point nearest the middle (the other village points are
//     removed), C Central front trench; round B craters and cover to fight over
//
// Everything placed goes under one "Map (generated)" object, which is
// rebuilt on every run, and the layout is seeded, so running it again gives
// the same map. Hand edits under it (moved, switched off, re-materialled,
// deleted or added objects) and hand-set spawn area and objective
// positions are carried over to the new build: see MapHandEdits. Every piece gets collision: prefabs from the WW1
// pack that ship without colliders (several buildings, the bridges) get
// mesh colliders, including the copies already standing in the village.
//
// Command line (Unity closed):
//   Unity.exe -batchmode -quit -projectPath <project>
//     -executeMethod MapBuilder.BuildFromCommandLine
// also renders pictures of the result into Builds/map-shots.
public static partial class MapBuilder
{
    private const string ScenePath = "Assets/Test Area.unity";
    private const string RootName = "Map (generated)";
    private const string PackFolder = "Assets/Stylized World War 1 - Western front";
    private const string LayerFolder = "Assets/Data/Map";

    // North (+z) is the Allied side, south (-z) the Central side.
    private const float CenterX = 45f;
    private const float GroundY = 1.007f;     // the village's ground; everything already placed sits on it
    private const float TerrainDepth = 10f;   // terrain below GroundY, room for trenches and craters
    private const int HeightRes = 2049;       // 0.625 m between samples on a 1280 m terrain
    private const int AlphaRes = 1024;
    // The battlefield is 200 x 508 m; the terrain goes on round it as open
    // country (fields, tree lines, farms, the front past either end) that
    // fades into the haze long before its edge.
    private static readonly Vector3 TerrainSize = new Vector3(1280f, 120f, 1280f);
    private static readonly Rect PlayArea = Rect.MinMaxRect(-55f, -(SpawnZ + 16f), 145f, SpawnZ + 16f);
    // The village round the canal crossing (PlanVillage). The hand-built one
    // that stood here is kept, switched off, under "Old Village (disabled)".
    private static readonly Rect Village = Rect.MinMaxRect(16f, -49f, 70f, 49f);

    // The canal: dry and unfinished, like the Canal du Nord in 1918, with
    // standing water in the bed. It runs east-west through the middle of
    // the village; the main stone bridge (objective B), a second stone bridge
    // and the viaduct cross it, and it can be walked round at either end.
    private const float CanalZ = 0f;
    private const float CanalWestX = 14f;      // slipway up at the small village
    private const float CanalEastX = 84f;      // slipway up past the viaduct
    private const float CanalRamp = 7f;
    private const float CanalHalfBed = 3f;
    private const float CanalBank = 1f;        // 2.5 m up over 1 m: no climbing out except by the ramps
    private const float CanalRampWidth = 1.8f;  // a ramp is cut into the bank, running along it
    private const float CanalRampLength = 7.5f; // 2.5 m up: about 18 degrees
    private const float CanalBedY = GroundY - 2.5f;
    private const float MainBridgeX = CenterX;
    private const float WestBridgeX = 24f;
    private const float BridgeDeckY = GroundY + 1.25f;   // stone bridges, on earth embankments
    private const float StoneBridgeDeck = 3.95f;  // Bld_Bridge_02: deck top above its base
    private const float StoneBridgeHalfWidth = 2.33f;
    private const float StoneBridgeHalfLength = 10f;
    private const float BridgeRampLength = 9f;
    private const float ViaductX = 64.9f;
    // Bld_Bridge_01: deck 3.25 m above its base, the top of the arch 2.88 m. Taller
    // than the pack made it and with only its feet in the ground, so that a man
    // walks through under it: 3.1 m at the top of the arch, 2 m three metres to the side.
    private const float ViaductTall = 1.22f;
    private const float ViaductBaseY = GroundY - 0.35f;
    private const float ViaductDeckY = ViaductBaseY + 3.25f * ViaductTall;
    private const float ViaductHalfWidth = 1.9f;
    private const float ViaductRampLength = 12f;
    // The viaduct runs right across no man's land: Bld_Bridge_01 segments
    // (12 m, one 8 m arch each) every 9.8 m, one arch over the
    // canal, earth ramps down at both ends short of the wire.
    private const float ViaductSpacing = 9.8f;
    private const int ViaductHalfCount = 5;
    private const float ViaductEndZ = ViaductHalfCount * ViaductSpacing + 6f;

    // Twice the distances of the first layout (front 72, spawn 119): B to A
    // or C is 144 m, a spawn to its trench objective 94 m. The village round
    // B is unchanged; the ground between it and the wire is no man's land.
    private const float FrontZ = 144f;         // front trench line, +/- per side
    private const float WireZ1 = 131f;
    private const float WireZ2 = 135.5f;
    private const float NoMansSwell = 1.9f;     // long swells in no man's land, metres up and down at most
    private const float NoMansDips = 0.6f;      // and short ones, about 24 m from one to the next
    private const float SpawnZ = 238f;         // spawn trench line, +/- per side
    private const float OldLineZ = 100f;       // an overrun trench line from an earlier year, in no man's land
    private const float TrenchWestX = -39f;    // a bay centred on the road at x 45
    private const float TrenchEastX = 109.5f;
    private const float BayLength = 12f;
    private const float TraverseLength = 7.5f;
    private const float TraverseRecess = 6f;
    private const float LaneMinX = 31f;        // no wire here: the way to the village
    private const float LaneMaxX = 61f;
    private const float FrontDepth = 1f;       // cover for a man who crouches; dug on to 2 m (DigRules.TrenchDepth) for full cover
    // Bld_Bunker_01 at 1x: door 0.65 m wide, 1.3 m tall, sill 0.7 m up, body
    // 6 x 2.7 m from a pivot on the door face. At 1.5x, sunk by the sill
    // height, the door is about 1 m wide and 1.95 m tall at ground level and
    // the ground is the floor inside (2.3 m to the ceiling).
    private const float BunkerScale = 1.5f;
    private const float BunkerSillHeight = 0.7f;
    private const float SpawnDepth = 2f;       // planked up to the top (MapBuilder.TrenchTimber)
    // The pack's house doors are 2 m by 0.8: a man (1.8 m and 0.7 across, and he
    // keeps 8 cm from everything) did not fit. Every house and ruin is this much
    // larger, round its own middle; the plan goes by the pack's size.
    private const float HouseScale = 1.2f;
    private static readonly float[] CommsX = { -3.75f, 15.75f, 74.25f, 93.75f };   // behind traverses
    private static readonly float[] SapX = { 36f, 45f, 54f };                       // ramps out of the spawn trench
    private static readonly Vector2 HamletCenter = new Vector2(-2f, -1f);
    private const float HamletRadius = 22f;

    private class Zone
    {
        public Vector2 center;
        public float radius;
        public bool isRect;
        public Rect rect;
        public float falloff;

        public float DistanceOutside(Vector2 p)
        {
            if (isRect)
            {
                float dx = Mathf.Max(rect.xMin - p.x, 0f, p.x - rect.xMax);
                float dz = Mathf.Max(rect.yMin - p.y, 0f, p.y - rect.yMax);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }

            return Mathf.Max(0f, Vector2.Distance(p, center) - radius);
        }
    }

    private class Trench
    {
        public List<Vector2> points => pointsOwn;
        private List<Vector2> pointsOwn = new List<Vector2>();
        public readonly List<float> exits = new List<float>();
        public float depth = FrontDepth;
        public float depthEnd = -1f;     // >= 0: depth changes evenly to this at the last point
        public float level, levelEnd;    // but for this many metres at its start and at its end
        public float bareEnd;            // no planks along the last metres
        public System.Func<float, float> narrows;   // half its width there
        public float halfFloor = 1.4f;
        public float halfTop = 2.3f;
        public float berm = 0.2f;
        public float bermWidth = 2.4f;
        public bool rampStart = true;
        public bool rampEnd = true;
        public bool lined;               // planked up both sides (MapBuilder.TrenchTimber)
        public float linedFloor = 1.6f;  // where the planks stand: half the way across
        public bool easy;                // its bare sides can be walked up (EasyBank)
        public bool old;                 // the planks are rotten: players put walls in their place
        public readonly List<(float from, float to)> finished = new List<(float, float)>();   // stretches as deep as a trench gets
        public Trench former;            // as it ran when the dice were thrown for what stands about (MapBuilder.SpawnLine)
        public bool added;               // dug after they were
        public int parados;              // the side (+/-1) whose far bank is thrown up higher; 0: both alike
        public float[] cumulative;
        public Rect bounds;

        public Trench Copy()
        {
            var copy = (Trench)MemberwiseClone();
            copy.pointsOwn = new List<Vector2>(points);
            copy.Finish();
            return copy;
        }

        public Vector2 PointAt(float along)
        {
            int i = 0;
            while (i + 2 < points.Count && cumulative[i + 1] < along) i++;
            return Vector2.Lerp(points[i], points[i + 1], Mathf.InverseLerp(cumulative[i], cumulative[i + 1], along));
        }

        public float Length => cumulative[cumulative.Length - 1];

        public void Finish()
        {
            cumulative = new float[points.Count];
            Vector2 min = points[0], max = points[0];

            for (int i = 1; i < points.Count; i++)
            {
                cumulative[i] = cumulative[i - 1] + Vector2.Distance(points[i - 1], points[i]);
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }

            float pad = halfTop + bermWidth + 1f;
            bounds = Rect.MinMaxRect(min.x - pad, min.y - pad, max.x + pad, max.y + pad);
        }

        // rounded: as the ground is shaped, the corners of earth on the inside
        // of a turn rounded off. The plan goes by the plain distance.
        public void Nearest(Vector2 p, out float distance, out float along, bool rounded = false)
        {
            distance = float.MaxValue;
            along = 0f;
            int nearest = 0;

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 a = points[i];
                Vector2 ab = points[i + 1] - a;
                float lengthSq = ab.sqrMagnitude;
                float t = lengthSq > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq) : 0f;
                float d = Vector2.Distance(p, a + ab * t);

                if (d < distance)
                {
                    distance = d;
                    along = cumulative[i] + t * Mathf.Sqrt(lengthSq);
                    nearest = i;
                }
            }

            if (rounded)
            {
                distance = Mathf.Max(0f, Mathf.Min(RoundOff(p, nearest, nearest - 1, distance), RoundOff(p, nearest, nearest + 1, distance)));
            }
        }

        private float RoundOff(Vector2 p, int nearest, int other, float distance)
        {
            if (other < 0 || other >= points.Count - 1)
            {
                return distance;
            }

            int first = Mathf.Min(nearest, other);
            Vector2 corner = points[first + 1];
            Vector2 into = (corner - points[first]).normalized, on = (points[first + 2] - corner).normalized;
            float turn = into.x * on.y - into.y * on.x;
            Vector2 way = p - corner;

            // On the side it turns to only: the outside is round already.
            if ((into.x * way.y - into.y * way.x) * turn <= 0f || (on.x * way.y - on.y * way.x) * turn <= 0f)
            {
                return distance;
            }

            Vector2 a = points[other], ab = points[other + 1] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return SmoothMin(distance, Vector2.Distance(p, a + ab * t), 2.6f * Mathf.Abs(turn));
        }

        // 1 = full depth; 0 at the ends and at the land bridges.
        public float DepthFactor(float along)
        {
            float f = 1f;

            if (rampStart) f *= Smooth(0f, 4f, along);
            if (rampEnd) f *= Smooth(Length, Length - 5f, along);

            foreach (float exit in exits)
            {
                f *= Smooth(1.8f, 4.5f, Mathf.Abs(along - exit));
            }

            return f;
        }

        public float DepthAt(float along)
        {
            float own = depthEnd >= 0f ? Mathf.Lerp(depth, depthEnd, Mathf.Clamp01((along - level) / (Length - levelEnd - level))) : depth;
            return Mathf.Lerp(own, SpawnDepth, Finished(along));
        }

        private float Finished(float along)
        {
            float most = 0f;

            foreach ((float from, float to) in finished)
            {
                most = Mathf.Max(most, Smooth(from - 3.5f, from, along) * Smooth(to + 3.5f, to, along));
            }

            return most;
        }

        // 1 = cut straight for planks, with a steep bank right behind them; 0 = as
        // it was dug and weathered.
        public float Straight(float along)
        {
            return lined ? Smooth(TimberFrom - 0.15f, TimberFrom + 0.1f, DepthAt(along) * DepthFactor(along)) : Finished(along);
        }
    }

    private struct Crater
    {
        public Vector2 center;
        public float radius;
        public float depth;
    }

    private static System.Random rng;
    private static readonly List<Zone> calmZones = new List<Zone>();
    private static readonly List<Trench> trenches = new List<Trench>();
    private static readonly List<Crater> craters = new List<Crater>();
    private static readonly List<Vector2> road = new List<Vector2>();
    private static readonly List<List<Vector2>> lanes = new List<List<Vector2>>();   // small dirt roads
    // Trench walls among them stand on the dig limit (TerrainDigManager.DigLimitY).
    private static readonly List<(FortificationType type, Team team, Vector2 at, float yaw)> wirePlans =
        new List<(FortificationType, Team, Vector2, float)>();
    private static readonly List<Vector3> occupied = new List<Vector3>(); // x, z, radius
    private static readonly List<(string prefab, Vector2 at, float yaw, float scale, float sink, float align, string group)> planned =
        new List<(string, Vector2, float, float, float, float, string)>();
    private static Dictionary<string, string> prefabPaths;
    private static Terrain terrain;
    private static StringBuilder report;

    [MenuItem("Tools/Wire and Warfare/Build Western Front Map", priority = 20)]
    public static void BuildFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Build Western Front Map",
                "Rebuilds the terrain and everything under \"" + RootName + "\" in " + ScenePath +
                ", moves the team spawn areas into the spawn trenches, sets up the objectives (A and C are the front " +
                "trenches), switches off the old practice range and adds missing colliders to the WW1 pack buildings " +
                "already in the scene.\n\nHand edits under \"" + RootName + "\" (moved, switched off, re-materialled, " +
                "deleted or added objects) and moved spawn areas and objectives are kept, unless the builder now makes " +
                "that piece differently. Component changes are not kept.\n\nThe scene is saved afterwards.", "Build", "Cancel"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Build();
    }

    public static void BuildFromCommandLine()
    {
        Build();
        TakeShots("after");
    }

    public static void ShotsFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        TakeShots("current");
    }

    // The ground's grass, mud and dirt only: nothing is moved or rebuilt and
    // the scene is not touched (the painting lives in the terrain asset).
    [MenuItem("Tools/Wire and Warfare/Repaint Map Ground", priority = 21)]
    public static void RepaintFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Repaint();
        }
    }

    public static void RepaintFromCommandLine()
    {
        if (!Repaint())
        {
            return;
        }

        string folder = Path.GetFullPath("Builds/map-shots");
        Directory.CreateDirectory(folder);
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        Shoot(folder, "ground-1-overhead", new Vector3(CenterX, 600f, 0f), Quaternion.Euler(90f, 0f, 0f), 280f);
        Shoot(folder, "ground-2-village", new Vector3(45f, 300f, 0f), Quaternion.Euler(90f, 0f, 0f), 85f);
        RenderSettings.fog = fog;
        Shoot(folder, "ground-3-canal-above", new Vector3(42f, 46f, 52f), Quaternion.Euler(42f, 180f, 0f), 0f);
        Shoot(folder, "ground-4-road", Eye(45f, FrontZ + 28f) + Vector3.up * 2f, Quaternion.Euler(8f, 180f, 0f), 0f);
    }

    private static bool Repaint()
    {
        EditorSceneManager.OpenScene(ScenePath);

        if (!BeginPlan())
        {
            return false;
        }

        footprints.Clear();
        PlanLayout();

        // The plan must be the one the ground was shaped from, or the mud
        // would be painted beside the trenches.
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.transform.position;
        float step = TerrainSize.x / (HeightRes - 1);
        int off = 0, samples = 0;

        for (int iz = 8; iz < data.heightmapResolution; iz += 24)
        {
            for (int ix = 8; ix < data.heightmapResolution; ix += 24)
            {
                samples++;
                float planned = Height(origin.x + ix * step, origin.z + iz * step);
                off += Mathf.Abs(planned - (data.GetHeight(ix, iz) + origin.y)) > 0.05f ? 1 : 0;
            }
        }

        if (data.heightmapResolution != HeightRes || off > samples / 50)
        {
            Debug.LogError("[MapBuilder] Not repainted: the ground is not the one this builder shapes (" + off + " of " + samples
                + " samples off). Run Build Western Front Map first.");
            return false;
        }

        PaintTerrain();
        AssetDatabase.SaveAssets();
        Debug.Log("[MapBuilder] Ground repainted (" + off + " of " + samples + " height samples off the plan).");
        return true;
    }

    // Everything planned so far forgotten, the seed set. False without a terrain.
    private static bool BeginPlan()
    {
        rng = new System.Random(1916);
        calmZones.Clear();
        trenches.Clear();
        craters.Clear();
        road.Clear();
        lanes.Clear();
        wirePlans.Clear();
        occupied.Clear();
        planned.Clear();
        tiltedPlans.Clear();
        canalRamps.Clear();
        brookBed = null;
        ClearTrenchTimber();
        ClearTrenchLife();
        ClearSpawnLine();
        ClearFarCountry();
        report = new StringBuilder("[MapBuilder]\n");
        IndexPrefabs();

        terrain = Object.FindAnyObjectByType<Terrain>();

        if (terrain == null)
        {
            Debug.LogError("[MapBuilder] No Terrain in " + ScenePath + ".");
            return false;
        }

        return true;
    }

    private static void Build()
    {
        TrenchKitSetup.SetUp();
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(ScenePath);

        if (!BeginPlan())
        {
            return;
        }

        MapHandEdits.Begin();
        ConvertPackMaterials();
        footprints.Clear();
        RetireOldVillage();
        PlanLayout();
        ShapeTerrain();
        PaintTerrain();

        MapHandEdits.SetAside();
        GameObject root = new GameObject(RootName);
        PlaceProps(root.transform);
        OutOfTheTrenches(root.transform);
        PlaceTrenchTimber(root.transform);
        PlaceTrenchLife(root.transform);
        PlaceBridges(root.transform);
        PlaceBrook(root.transform);
        TerrainDigManager digging = Object.FindAnyObjectByType<TerrainDigManager>(FindObjectsInactive.Include);
        BakeDigLimits(digging, false);
        PlaceWire(root.transform);
        PlaceBarricades(root.transform);
        PlaceWayWalls(root.transform);
        PlaceCanalWater(root.transform);
        MoveOldPracticeRange();
        MoveSpawnAreas();
        SetUpObjectives(scene);
        MapBounds bounds = PlaceMapBounds(root.transform);
        int fixedExisting = AddMissingCollidersToScene(root);
        PlaceVillageLife(root.transform);
        PlaceLightRailway(root.transform);
        SettleHanging(root.transform);
        PlaceSpentCases(root.transform);
        PlaceTankRest(root.transform);
        WalkOverLooseShells(root.transform);
        FollowTheGround(root.transform);
        PlaceTrenchSigns(root.transform);
        PlacePuddles(root.transform);
        PlaceRats(root.transform);
        PlaceEliteKits(root.transform);
        MapHandEdits.Finish(root, report);
        DressNature(root.transform);
        WalkOverLooseShells(root.transform);    // and those put there by hand
        BakeDigLimits(digging, true);   // again round what the user has moved
        CheckBounds(bounds);
        SetAtmosphere();
        AmbienceSetup.Apply(report);
        Physics.SyncTransforms();
        PlantGrass();
        CheckCollision(root.transform);
        CheckWalks(root.transform);
        CheckHanging(root.transform);
        CheckArches();
        CheckFiringLanes();
        CheckCoveredWays();
        PlaceGarrison(scene, root.transform);
        CheckEliteKits(root.transform);
        PlaceFlags();

        report.AppendLine("Existing pack objects given colliders: " + fixedExisting);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log(report.ToString());
    }

    // ---------------------------------------------------------------- layout

    private static void PlanLayout()
    {
        // Ground that must stay flat: the village and what is already there,
        // and the small village where the practice range stood.
        calmZones.Add(new Zone { isRect = true, rect = Village, falloff = 12f });
        calmZones.Add(new Zone { center = HamletCenter, radius = HamletRadius, falloff = 8f });
        calmZones.Add(new Zone
        {
            isRect = true,
            rect = Rect.MinMaxRect(CanalWestX - 1f, CanalZ - 7f, CanalEastX + 1f, CanalZ + 7f),
            falloff = 4f
        });
        GatherVillageObstacles();
        PlanViaduct();
        PlanCanalRamps();

        foreach (int side in new[] { 1, -1 })
        {
            PlanTrenches(side);
            PlanSpawnTrench(side);
        }

        PlanLanes();
        PlanHamlet();
        PlanCanalDressing();
        PlanVillage();

        foreach (int side in new[] { 1, -1 })
        {
            PlanCamp(side);
        }

        // From here on new pieces draw from farRng: the map's own sequence
        // must not shift, or every piece after (and the hand edits kept on
        // them) would move.
        PlanFarLanes();
        PlanRoadAndFarm();
        PlanEastFlank();
        PlanWrecks();
        PlanOldLine();
        PlanFarFront();
        PlanCraters();
        PlanFarCraters();

        // Last, with its own random sequence: bunkers on the flanks and the
        // extra wire (MapBuilder.Flanks).
        PlanFlanks();
        foreach (int side in new[] { 1, -1 }) PlanSideTrenches(side);
        PlanFinishedBays();
        PlanBrook();
    }

    private static void PlanTrenches(int side)
    {
        // Front line: fire bays with traverses set back behind them, the
        // Greek-key pattern of the real thing. Shallow, so full cover means
        // digging in.
        Trench front = new Trench { easy = true };
        float z0 = FrontZ * side;
        float zBack = (FrontZ + TraverseRecess) * side;
        float x = TrenchWestX;
        front.points.Add(new Vector2(x, z0));
        var bays = new List<(float start, float end)>();

        while (x < TrenchEastX - 0.1f)
        {
            float bayEnd = Mathf.Min(x + BayLength, TrenchEastX);
            bays.Add((x, bayEnd));
            front.points.Add(new Vector2(bayEnd, z0));
            x = bayEnd;

            if (x + TraverseLength + 2f < TrenchEastX)
            {
                front.points.Add(new Vector2(x, zBack));
                front.points.Add(new Vector2(x + TraverseLength, zBack));
                front.points.Add(new Vector2(x + TraverseLength, z0));
                x += TraverseLength;
            }
        }

        front.Finish();

        // Two of them finished already.
        foreach (int b in FinishedBays)
        {
            Vector2 middle = new Vector2((bays[b].start + bays[b].end) * 0.5f, z0);
            front.Nearest(middle, out _, out float alongBay);
            front.finished.Add((alongBay - BayLength * 0.5f, alongBay + BayLength * 0.5f));
            finishedBays.Add((middle, side));
        }

        // Land bridges: the road crossing at x 45 and one either side.
        float[] exitX = { 6f, CenterX, 84f };
        var bayHasExit = new HashSet<int>();

        foreach (float wanted in exitX)
        {
            int best = 0;

            for (int b = 1; b < bays.Count; b++)
            {
                if (Mathf.Abs((bays[b].start + bays[b].end) * 0.5f - wanted) < Mathf.Abs((bays[best].start + bays[best].end) * 0.5f - wanted))
                {
                    best = b;
                }
            }

            front.Nearest(new Vector2((bays[best].start + bays[best].end) * 0.5f, z0), out _, out float along);
            front.exits.Add(along);
            bayHasExit.Add(best);
        }

        trenches.Add(front);

        // Communication trenches from behind the traverses back to the spawn
        // trench, getting deeper towards it.
        for (int c = 0; c < CommsX.Length; c++)
        {
            float xc = CommsX[c];
            Trench com = new Trench { rampStart = false, rampEnd = false, depth = FrontDepth, depthEnd = SpawnDepth, lined = true, linedFloor = 1.85f, old = true };
            com.points.Add(new Vector2(xc, zBack));
            float[] wiggle = { 3f, -3f, 2f, -1f };

            for (int k = 0; FrontZ + 14f + 8f * k < SpawnZ - 6f; k++)
            {
                com.points.Add(new Vector2(xc + wiggle[k % wiggle.Length], (FrontZ + 14f + 8f * k) * side));
            }

            com.points.Add(new Vector2(xc, SpawnZ * side));
            com.Finish();
            BendIntoSpawnLine(com, c, side);
            trenches.Add(com);
        }

        // Trench walls along the front of every fire bay but the ones with a
        // land bridge, buried down to the dig floor. Nothing else stands on
        // the trench floor or lip: props there float once players dig.
        var exitBayCentres = new List<float>();
        foreach (int b in bayHasExit) exitBayCentres.Add((bays[b].start + bays[b].end) * 0.5f);
        PlanTrenchWalls(front, side, z0, p =>
        {
            foreach (float ex in exitBayCentres) if (Mathf.Abs(p.x - ex) < BayLength * 0.5f + 0.5f) return true;
            return false;
        });

        // Two bunkers just behind the line, either side of the road.
        foreach (float bx in new[] { 30f, 60f })
        {
            PlanBunker(new Vector2(bx, (FrontZ + 15f) * side), side, "Trenches");
        }

        // Barbed wire belts in front of the line, open in the middle lane:
        // low wire close in (hurts and slows), short runs of high wire
        // further out (blocks until it is cut or blown).
        Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;

        for (float wx = TrenchWestX + 1.6f; wx < TrenchEastX; wx += 3.2f)
        {
            if (wx > LaneMinX && wx < LaneMaxX || Rand(0f, 1f) < 0.15f)
            {
                continue;
            }

            wirePlans.Add((FortificationType.LowWire, team, new Vector2(wx + Rand(-0.3f, 0.3f), WireZ1 * side + Rand(-0.4f, 0.4f)), Rand(-6f, 6f)));
        }

        for (float run = TrenchWestX + Rand(0f, 6f); run < TrenchEastX; run += 9.6f + Rand(5f, 9f))
        {
            for (int i = 0; i < 3; i++)
            {
                float wx = run + i * 3.2f;

                if (wx > LaneMinX && wx < LaneMaxX || wx > TrenchEastX)
                {
                    continue;
                }

                wirePlans.Add((FortificationType.HighWire, team, new Vector2(wx, WireZ2 * side + Rand(-0.3f, 0.3f)), Rand(-4f, 4f)));
            }
        }
    }

    // The team's spawn trench across the back: deep, sandbagged and with
    // bunkers in front, so players spawn under cover. Ramps (saps) lead out
    // towards the front; the road starts at the middle one.
    private static void PlanSpawnTrench(int side)
    {
        float z = SpawnZ * side;
        Trench spawn = new Trench { depth = SpawnDepth, berm = 0.3f, lined = true, linedFloor = 1.9f };

        foreach (Vector2 p in SpawnLineBefore)
        {
            spawn.points.Add(new Vector2(p.x, z + p.y * side));
        }

        spawn.Finish();
        SpawnLine(spawn, side);
        trenches.Add(spawn);
        spawnTrenchBySide[side] = spawn;

        foreach (float sx in SapX)
        {
            Trench sap = new Trench { depth = SpawnDepth, rampStart = false, berm = 0f, lined = true };
            sap.points.Add(new Vector2(sx, z));
            sap.points.Add(new Vector2(sx, z - 9f * side));
            sap.Finish();
            trenches.Add(sap);
        }

        foreach (float bx in new[] { 4f, 25f, 63.5f, 82.5f })     // clear of the communication trenches' planks
        {
            PlanBunker(new Vector2(bx, z - 9.5f * side), side, "Spawn Trenches");
            spawnBunkers.Add((new Vector2(bx, z - 9.5f * side), side));
        }
    }

    private static void PlanCamp(int side)
    {
        bool allied = side > 0;
        float facing = allied ? 180f : 0f;

        // Artillery emplacements with a sandbag U in front.
        string[] guns = allied ? new[] { "Veh_BL-9.2_01", "Veh_QF-18_01" } : new[] { "Veh_21-CM_01", "Veh_FK-96_01" };
        float[] gunX = { 27f, 63f };

        for (int i = 0; i < 2; i++)
        {
            Vector2 gun = new Vector2(gunX[i], Rear(97f) * side);
            Plan(guns[i], gun, facing + Rand(-8f, 8f), 1f, 0.05f, 0.5f, "Camps");
            Reserve(gun, 4.5f, 4f);
            Plan("Prop_Sandbag_Wall_01", gun + new Vector2(0f, -5f * side), 0f, 1f, 0.1f, 0f, "Camps");
            Plan("Prop_Sandbag_Wall_02", gun + new Vector2(-3.6f, -3f * side), 90f, 1f, 0.1f, 0f, "Camps");
            Plan("Prop_Sandbag_Wall_02", gun + new Vector2(3.6f, -3f * side), 90f, 1f, 0.1f, 0f, "Camps");
            Plan(Pick("Prop_Shell_Stak_01", "Prop_Shell_Stak_02"), gun + new Vector2(3f, 3f * side), Rand(0f, 360f), 1f, 0f, 0f, "Camps");
            Plan(Pick("Prop_Shell_Sleeve_Stak_01", "Prop_Shell_Sleeve_Stak_02"), gun + new Vector2(-3f, 3.5f * side), Rand(0f, 360f), 1f, 0f, 0f, "Camps");
        }

        // Tents and stores behind the spawn trench, an aid post and dumps
        // between it and the front.
        (string prefab, float x, float z, float yaw)[] camp =
        {
            ("Bld_Tent_01", 18f, 129f, 0f),
            ("Bld_Tent_02", 72f, 129.5f, 90f),
            ("Bld_Tent_01", 96f, 128f, 0f),
            ("Prop_Crate_Pile_01", 33f, 128f, 10f),
            ("Prop_Crate_Pile_02", 57f, 128.5f, -20f),
            ("Prop_Crate_Pile_03", 6f, 128f, 40f),
            ("Prop_Barrel_Stak_01", 40f, 129f, 0f),
            ("Prop_Wood_Pile_01", 84f, 128.5f, 90f),
            ("Prop_LogPile_01", -6f, 128f, 15f),
            ("Prop_Campfire_01", 50f, 130f, 0f),
            ("Prop_Bench_01", 48f, 131f, 90f),
            ("Prop_Bench_01", 52.5f, 131f, 90f),
            ("Prop_FlagPole_01", 45f, 127.5f, 0f),
            ("Bld_Tent_02", 85f, 97.5f, 0f),
            ("Prop_Stretcher_01", 81f, 93f, 80f),
            ("Prop_Stretcher_02", 86f, 92.5f, 100f),
            ("Prop_Crate_Pile_01", 5f, 103f, 75f),
            ("Prop_Barrel_Stak_02", 9f, 98f, 30f),
            ("Prop_Wood_Tent_01", -12f, 104f, 30f),
            ("Prop_Sign_Schild_01", 48.5f, 106f, 160f)
        };

        foreach (var item in camp)
        {
            Vector2 at = new Vector2(item.x, Rear(item.z) * side);
            bool tent = item.prefab.StartsWith("Bld_Tent");

            if (NearTrench(at, tent ? 3.5f : 1.2f) || LaneDistance(at) < (tent ? 6f : 3f))
            {
                report.AppendLine("  camp item skipped (in the way): " + item.prefab + " at " + at);
                continue;
            }

            Plan(item.prefab, at, item.yaw + (allied ? 0f : 180f), 1f, 0.03f, 0.3f, "Camps");
            Reserve(at, tent ? 5f : 2f, 3f);
        }
    }

    // Spots behind the lines set by hand were laid out when the front
    // trench was at 72 and the spawn trench at 119: this keeps one in the
    // same place between the two lines (or as far behind the spawn trench)
    // now that they are further out.
    private static float Rear(float oldZ)
    {
        float a = Mathf.Abs(oldZ);
        float moved = a >= 119f ? a + (SpawnZ - 119f) : FrontZ + (a - 72f) * (SpawnZ - FrontZ) / 47f;
        return Mathf.Sign(oldZ) * moved;
    }

    // Small dirt roads: each spawn trench to the village (over the land
    // bridge and through the gap in the wire), and the small village to the
    // big one.
    private static void PlanLanes()
    {
        foreach (int side in new[] { 1, -1 })
        {
            // From the spawn trench to the main bridge.
            // From the spawn trench to the main bridge: the village's main street.
            float[] xs = { 45f, 44f, 46f, 45f, 45f, 44f, 46.5f, 43.5f, 45f, 45f, MainBridgeX };
            float[] zs = { SpawnZ - 9f, Rear(100f), Rear(88f), FrontZ + 1f, FrontZ - 6f, 104f, 78f, 56f, 46f, QuayStreetZ, 10.5f };
            var lane = new List<Vector2>();

            for (int i = 0; i < xs.Length; i++)
            {
                lane.Add(new Vector2(side > 0 ? xs[i] : 2f * CenterX - xs[i], zs[i] * side));
            }

            lanes.Add(lane);
        }

        // The small village's street, forking round the head of the canal
        // into the quay streets; the west bridge between them.
        lanes.Add(new List<Vector2> { new Vector2(-17f, -1.5f), new Vector2(0f, -0.5f), new Vector2(10f, 0f) });

        foreach (int side in new[] { 1, -1 })
        {
            lanes.Add(new List<Vector2> { new Vector2(10f, 0f), new Vector2(15f, 11f * side), new Vector2(19f, QuayStreetZ * side),
                new Vector2(ViaductX - 4f, QuayStreetZ * side) });
            lanes.Add(new List<Vector2> { new Vector2(WestBridgeX, QuayStreetZ * side), new Vector2(WestBridgeX, 10.5f * side) });
            lanes.Add(new List<Vector2> { new Vector2(19f, BackStreetZ * side), new Vector2(ViaductX - 4f, BackStreetZ * side) });
        }
    }

    // A small village where the practice range was: a street, two houses
    // still standing, ruins, yards and a few graves.
    private static void PlanHamlet()
    {
        (string prefab, float x, float z, float yaw, float sink)[] buildings =
        {
            ("Bld_House_01", -8f, 9.5f, 180f, 0.1f),
            ("Bld_House_02", 7f, 10f, 180f, 0.1f),
            ("Bld_House_Destroyed_Preset_01", -8f, -12f, 0f, 0.15f),
            ("Bld_House_Destroyed_02", 8f, -7.5f, 0f, 0.1f),
            ("Bld_House_Destroyed_08", 14f, -12f, 90f, 0.1f),
            ("Bld_Destroyed_House_Wood_04", -19.5f, 8f, 90f, 0.1f),
            ("Bld_House_Destroyed_Flue_01", -19f, -9f, 0f, 0.1f),
            ("Bld_Rubble_01", 1.5f, -10.5f, 30f, 0.1f)
        };

        foreach (var b in buildings)
        {
            Vector2 at = new Vector2(b.x, b.z);
            Plan(b.prefab, at, b.yaw, 1f, b.sink, 0f, "Small Village");
            occupied.Add(new Vector3(at.x, at.y, b.prefab.Contains("Preset") ? 7f : 4.5f));
        }

        // Front-yard fences along the street.
        foreach (float fx in new[] { -13.5f, -11.1f, -6.3f, -3.9f, 3.9f, 6.3f, 11.1f })
        {
            Plan(Pick("Prop_Fence_01_01", "Prop_Fence_01_02", "Prop_Fence_01_03", "Prop_Fence_01_04"), new Vector2(fx, 4.6f),
                Rand(-3f, 3f), 1f, 0.05f, 0f, "Small Village");
        }

        (string prefab, float x, float z, float yaw)[] props =
        {
            ("Prop_Barrel_01", -2.5f, 6f, 0f), ("Prop_LogPile_01", 13f, 14.5f, 80f), ("Prop_Wood_Pile_01", -14f, 14f, 0f),
            ("Prop_Bench_01", 0.5f, 5.6f, 0f), ("Prop_Table_01", 1.5f, 13.5f, 20f), ("Prop_Crate_Pile_02", 3.5f, -5f, 30f),
            ("Prop_Bucket_01", -1.5f, -5.2f, 0f), ("Prop_Barrel_Half_01", 12f, -4.5f, 0f), ("Prop_Sign_Schild_03", 11f, 3.4f, 270f),
            ("Prop_Sandbag_Wall_01", 12.5f, -3.8f, 90f), ("Prop_Sandbag_Wall_02", -16f, 3.4f, 90f), ("Prop_Barricade_01", 12.5f, 4.8f, 70f),
            ("Prop_Grave_Cross_01", -4f, 17.5f, 0f), ("Prop_Grave_Cross_02", -2f, 17.5f, 0f), ("Prop_Grave_Cross_01", 0f, 17.6f, 0f),
            ("Prop_Grave_Cross_02", -4f, 19.5f, 0f), ("Prop_Grave_Cross_01", -2f, 19.6f, 0f), ("Prop_Crate_04", -12f, -5f, 15f)
        };

        foreach (var p in props)
        {
            Plan(p.prefab, new Vector2(p.x, p.z), p.yaw, 1f, 0.03f, 0.2f, "Small Village");
        }

        report.AppendLine("Small village: " + buildings.Length + " buildings at " + HamletCenter);
    }

    // What already stands in the village (the hand-built buildings, tents,
    // bridges, the tank): new cover and craters keep clear of it.
    private static void GatherVillageObstacles()
    {
        Rect near = Rect.MinMaxRect(Village.xMin - 4f, Village.yMin - 4f, Village.xMax + 4f, Village.yMax + 4f);
        int count = 0;

        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            // Not the ambience either: its cloud dome has bounds 100 km
            // wide and would fill the whole map.
            if (root.name == RootName || root.name == "Old Practice Range (disabled)" || root.name == AmbienceSetup.RootName || root.name == FlagsRootName
                || !root.activeInHierarchy || root.GetComponentInChildren<Terrain>() != null)
            {
                continue;
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                Vector3 c = r.bounds.center;

                if (r.GetComponentInParent<ObjectiveCaptureZone>() != null || !near.Contains(new Vector2(c.x, c.z))
                    || r is ParticleSystemRenderer || r.bounds.extents.x > 150f || r.bounds.extents.z > 150f)
                {
                    continue;
                }

                // Long things (bridges, the viaduct, walls) as a row of circles
                // rather than one circle as wide as they are long.
                Vector3 e = r.bounds.extents;
                float shortHalf = Mathf.Max(Mathf.Min(e.x, e.z), 0.5f);
                float longHalf = Mathf.Max(e.x, e.z);
                int steps = longHalf > 1.5f * shortHalf ? Mathf.CeilToInt(longHalf / shortHalf) : 0;

                for (int i = -steps; i <= steps; i++)
                {
                    float along = steps == 0 ? 0f : longHalf * i / steps;
                    Vector2 at = e.x > e.z ? new Vector2(c.x + along, c.z) : new Vector2(c.x, c.z + along);
                    occupied.Add(new Vector3(at.x, at.y, (steps == 0 ? longHalf : shortHalf) + 0.5f));
                }

                count++;
            }
        }

        report.AppendLine("Village: kept clear of " + count + " existing pieces");
    }

    // Something to fight over: craters, sandbag positions, barricades,
    // broken walls and junk round the village point, clear of the buildings
    // already there and of the point's own spawn ring.
    private static bool Clear(Vector2 p, float radius)
    {
        foreach (Vector3 o in occupied)
        {
            if (Vector2.Distance(p, new Vector2(o.x, o.y)) < o.z + radius) return false;
        }

        return true;
    }

    private static void PlanRoadAndFarm()
    {
        road.AddRange(new[]
        {
            new Vector2(118f, -660f), new Vector2(113f, -520f), new Vector2(121f, -400f), new Vector2(114f, -300f),
            new Vector2(120f, -215f), new Vector2(113f, -130f), new Vector2(120f, -42f), new Vector2(114f, 8f),
            new Vector2(121f, 58f), new Vector2(115f, 135f), new Vector2(120f, 220f), new Vector2(114f, 305f),
            new Vector2(121f, 410f), new Vector2(115f, 530f), new Vector2(119f, 660f)
        });

        Vector2 farmhouse = new Vector2(132f, 24f);
        Plan("Bld_House_Destroyed_Preset_02", farmhouse, 90f, 1f, 0.15f, 0f, "Farm");
        Reserve(farmhouse, 9f, 6f);

        Vector2 barn = new Vector2(131f, -30f);
        Plan("Bld_House_Destroyed_04", barn, -90f, 1f, 0.15f, 0f, "Farm");
        Reserve(barn, 7f, 6f);

        Vector2 chimney = new Vector2(104f, 42f);
        Plan("Bld_House_Destroyed_Flue_01", chimney, 20f, 1f, 0.1f, 0f, "Farm");
        Reserve(chimney, 3f, 3f);

        // Fences along the farm side of the road and round the yard.
        for (float fz = 10f; fz < 40f; fz += 2.45f)
        {
            if (Rand(0f, 1f) < 0.28f) continue;
            Plan(Pick("Prop_Fence_01_01", "Prop_Fence_01_02", "Prop_Fence_01_03", "Prop_Fence_01_04"),
                new Vector2(RoadX(fz) + 5f, fz), 90f + Rand(-4f, 4f), 1f, 0.05f, 0f, "Farm");
        }

        for (float fz = -42f; fz < -18f; fz += 2.45f)
        {
            if (Rand(0f, 1f) < 0.28f) continue;
            Plan(Pick("Prop_Fence_01_01", "Prop_Fence_01_02", "Prop_Fence_01_03", "Prop_Fence_01_04"),
                new Vector2(RoadX(fz) + 5f, fz), 90f + Rand(-4f, 4f), 1f, 0.05f, 0f, "Farm");
        }

        (string prefab, float x, float z)[] yard =
        {
            ("Prop_Wood_Pile_02", 138f, 14f), ("Prop_LogPile_02", 126f, 36f), ("Prop_Barrel_01", 137f, 31f),
            ("Prop_Barrel_Half_01", 125f, -22f), ("Prop_Bucket_01", 136f, -24f), ("Prop_Crate_04", 124f, 16f),
            ("Prop_Wood_Tent_02", 138f, -38f)
        };

        foreach (var item in yard)
        {
            Plan(item.prefab, new Vector2(item.x, item.z), Rand(0f, 360f), 1f, 0.03f, 0.3f, "Farm");
        }

        // Telegraph poles down the road, a few knocked crooked.
        for (float pz = -128f; pz < 130f; pz += 24f)
        {
            float px = RoadX(pz) - 4.5f;
            float tilt = Rand(0f, 1f) < 0.4f ? Rand(-9f, 9f) : 0f;
            Plan(Rand(0f, 1f) < 0.8f ? "Prop_Powerpole_01_01" : Pick("Prop_Powerpole_01_02", "Prop_Powerpole_01_03"),
                new Vector2(px, pz), 90f + Rand(-5f, 5f), 1f, 0.2f, 0f, "Farm", tilt);
        }
    }

    private static void PlanWrecks()
    {
        (string prefab, float x, float z, float yaw)[] wrecks =
        {
            // (the east flank has its own: PlanEastFlank)
            ("Veh_Mark_5_Male_Destroyed_01", 12f, 40f, 165f),
            ("Veh_FT-17_Destroyed_01", 6f, -43f, -25f),
            ("Veh_RollsRoyce_ArmoredCar_Destroyed_01", 118f, FrontZ + 4f, 12f),
            // In the wide no man's land, cover on the way to the wire.
            ("Veh_Mark_5_Women_Destroyed_01", -6f, 88f, 20f),
            ("Veh_Whippet_Destroyed_01", 96f, 112f, 200f),
            ("Veh_A7V_Destroyed_01", 18f, -114f, 160f),
            ("Veh_Saint_Chamon_Destroyed_01", 102f, -84f, -30f)
        };

        foreach (var wreck in wrecks)
        {
            Vector2 at = new Vector2(wreck.x, wreck.z);
            Plan(wreck.prefab, at, wreck.yaw, 1f, 0.25f, 0.6f, "Wrecks");
            Reserve(at, 6f, 5f);
        }
    }

    private static void PlanCraters()
    {
        int placed = 0;

        for (int attempt = 0; attempt < 8000 && placed < 240; attempt++)
        {
            float roll = Rand(0f, 1f);
            Vector2 p;

            if (roll < 0.66f)
            {
                p = new Vector2(Rand(-50f, 140f), Rand(18f, WireZ1 - 5f) * (Rand(0f, 1f) < 0.5f ? 1f : -1f));     // no-man's land
            }
            else if (roll < 0.86f)
            {
                p = new Vector2(Rand(0f, 1f) < 0.5f ? Rand(-50f, 18f) : Rand(82f, 140f), Rand(-18f, 18f)); // flanks
            }
            else
            {
                p = new Vector2(Rand(-50f, 140f), Rand(FrontZ + 8f, SpawnZ + 9f) * (Rand(0f, 1f) < 0.5f ? 1f : -1f));     // rear
            }

            bool rear = Mathf.Abs(p.y) > FrontZ + 4f;
            float radius = rear ? Rand(1.8f, 3.2f) : Rand(2f, 5.5f);

            if (!IsFree(p, radius + 2f) || NearTrench(p, radius + 2.5f) || RoadDistance(p) < radius + 3f || LaneDistance(p) < radius + 2.5f)
            {
                continue;
            }

            bool overlaps = false;

            foreach (Crater other in craters)
            {
                if (Vector2.Distance(other.center, p) < 0.8f * (other.radius + radius))
                {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps)
            {
                continue;
            }

            craters.Add(new Crater { center = p, radius = radius, depth = radius * Rand(0.22f, 0.32f) });
            placed++;
        }

        report.AppendLine("Craters: " + placed);
    }

    // ---------------------------------------------------------------- terrain

    // untouched: without trenches and craters, as the ground lay before the war.
    private static float Height(float x, float z, bool untouched = false)
    {
        Vector2 p = new Vector2(x, z);
        float calm = Calm(p);
        float h = GroundY;

        float roughness = x < 10f || x > 92f ? 1.4f : 0.9f;
        h += calm * roughness * Fbm(x, z, 0.02f, 3);
        h += calm * 1.1f * Fbm(x + 400f, z + 400f, 0.006f, 2);

        // No man's land rolls: swells and dips a man can use, long ones and short
        // ones. Not under the wire and the trenches, where walls and planks have to
        // meet.
        float open = calm * Smooth(WireZ1 + 5f, WireZ1 - 14f, Mathf.Abs(z));

        if (open > 0f)
        {
            h += open * (NoMansSwell * Fbm(x - 800f, z + 1300f, 0.013f, 2) + NoMansDips * Fbm(x + 1500f, z - 900f, 0.042f, 2));
        }

        // The camps sit on a gentle rise behind each line.
        h += 2.5f * (Smooth(FrontZ + 12f, SpawnZ + 11f, z) + Smooth(FrontZ + 12f, SpawnZ + 11f, -z));

        // Past the edge of the map (an outline that wanders: EdgeDistance)
        // the country goes on: a slight rise at the line, fields rolling
        // gently away, then low hills far off where the haze takes them. No
        // bank hems the map in; the out-of-bounds line does that.
        float edge = EdgeDistance(p);
        h += 0.8f * Smooth(-25f, 5f, edge);
        h += Smooth(10f, 120f, edge) * (1.2f + 2.6f * (0.5f + 0.5f * Fbm(x + 900f, z + 900f, 0.006f, 3)));
        h += 16f * Smooth(170f, 380f, edge) * (0.6f + 0.4f * Fbm(x - 500f, z + 250f, 0.004f, 2));

        float carve = 0f;
        float berm = 0f;
        float otherDistance = float.MaxValue, otherDepth = 0f;

        foreach (Trench trench in trenches)
        {
            if (untouched || !trench.bounds.Contains(p))
            {
                continue;
            }

            trench.Nearest(p, out float distance, out float along, !trench.lined);
            float factor = trench.DepthFactor(along);

            if (factor <= 0f)
            {
                continue;
            }

            // Dug by hand, rained on and shelled: the banks wander, mostly
            // outwards (what is planned against them needs the floor), and the
            // earth thrown up along them is not even either.
            // Behind planks it is cut straight.
            float straight = trench.Straight(along);
            distance = Mathf.Max(0f, distance - (1f - straight) * (0.15f + 0.4f * Fbm(x + 7100f, z + 7300f, 0.2f, 2)));
            float depth = trench.DepthAt(along) * factor;
            float planks = trench.linedFloor + (trench.lined ? 0.3f : 0f);   // earth of its own behind those of TrenchTimber
            float floor = Mathf.Lerp(trench.halfFloor, planks, straight), top = Mathf.Lerp(trench.halfTop, planks + (trench.lined ? 0.6f : 0.45f), straight);

            if (trench.narrows != null && along > trench.Length - trench.bareEnd)
            {
                floor = trench.narrows(along) + 0.45f;
                top = floor + 0.6f;
            }

            float share = Bank(floor, top, distance), easy = trench.easy ? 1f - Walled(p) : 0f;

            if (easy > 0f)
            {
                share = Mathf.Lerp(share, EasyBank(trench.halfFloor, trench.DepthAt(along), distance), easy);
            }

            carve = Mathf.Max(carve, depth * share);

            // Where one trench runs into another.
            if (otherDepth > 0f)
            {
                carve = Mathf.Max(carve, Mathf.Min(depth, otherDepth)
                    * Bank(floor, top, SmoothMin(distance, otherDistance, Mathf.Lerp(2.2f, 0.6f, straight))));
            }

            if (distance < otherDistance)
            {
                otherDistance = distance;
                otherDepth = depth;
            }

            bool behind = trench.parados != 0 && (z - trench.PointAt(along).y) * trench.parados > 0f;
            float bermWidth = behind ? ParadosWide : trench.bermWidth;

            if (distance > trench.halfTop && distance < trench.halfTop + bermWidth)
            {
                berm = Mathf.Max(berm, (behind ? ParadosHigh : trench.berm) * factor * (1f + 0.7f * Fbm(x - 7300f, z + 7100f, 0.13f, 2))
                    * Mathf.Sin(Mathf.PI * (distance - trench.halfTop) / bermWidth));
            }
        }

        if (!untouched) carve = Mathf.Max(carve, BunkerFloorCut(p));

        if (!untouched && firingLanes.Count > 0 && Mathf.Abs(z) > SpawnZ - BendAhead - 3f && Mathf.Abs(z) < SpawnZ + 4f)
        {
            carve = Mathf.Max(carve, FiringLaneCut(p, h));
            berm *= 1f - InFiringLane(p, LaneHalf, LaneTop, 0f, out _, out _);
        }

        float crater = 0f;

        foreach (Crater c in craters)
        {
            float dx = x - c.center.x;
            float dz = z - c.center.y;
            float reach = c.radius * 1.4f;

            if (untouched || dx > reach || dx < -reach || dz > reach || dz < -reach)
            {
                continue;
            }

            float u = Mathf.Sqrt(dx * dx + dz * dz) / c.radius;

            if (u < 1f)
            {
                float k = 1f - u * u;
                crater -= c.depth * k * k;
            }
            else if (u < 1.4f)
            {
                crater += 0.22f * c.depth * Mathf.Sin(Mathf.PI * (u - 1f) / 0.4f);
            }
        }

        crater = Mathf.Max(crater, -2.2f);
        float roadCut = 0.45f * (1f - Smooth(2.2f, 4f, RoadDistance(p)));

        // Small roads are worn a little into the ground, but not in the
        // villages, where buildings already stand on the flat.
        float villages = Smooth(0f, 6f, DistanceOutside(Village, p)) * Smooth(HamletRadius - 4f, HamletRadius + 2f, Vector2.Distance(p, HamletCenter));
        roadCut = Mathf.Max(roadCut, 0.12f * villages * (1f - Smooth(1.4f, 2.6f, LaneDistance(p))));

        return CanalAndViaduct(x, z, Brook(x, z, h + berm * (1f - Mathf.Clamp01(carve / 0.3f)) - carve + crater - roadCut));
    }

    // How much of the full depth there is this far from the middle: all of it on
    // the floor, a steep bank, and a worn edge at the top instead of a sharp one.
    private static float Bank(float floor, float top, float distance)
    {
        return 0.87f * (1f - Smooth(floor, top + 0.05f, distance)) + 0.13f * (1f - Smooth(top - 0.35f, top + 0.95f, distance));
    }

    // The same for a side a man walks up, 45 degrees at most, where no wall stands
    // before it: the deeper, the wider.
    private static float EasyBank(float floor, float depth, float distance)
    {
        return 1f - Ramp((distance - floor + 0.2f) / (1.85f * Mathf.Max(0.8f, depth)));
    }

    // 1 at the trench walls of the front line and behind them.
    private static float Walled(Vector2 p)
    {
        float nearest = float.MaxValue;

        foreach ((FortificationType type, Team _, Vector2 at, float yaw) in wirePlans)
        {
            if (type != FortificationType.OldTrenchWall || Mathf.Abs(at.x - p.x) > 5f || Mathf.Abs(at.y - p.y) > 5f)
            {
                continue;
            }

            float turn = yaw * Mathf.Deg2Rad;
            Vector2 along = new Vector2(Mathf.Cos(turn), -Mathf.Sin(turn));
            Vector2 off = p - at;
            nearest = Mathf.Min(nearest, (off - along * Mathf.Clamp(Vector2.Dot(off, along), -1.5f, 1.5f)).magnitude);
        }

        return 1f - Smooth(1.5f, 2.4f, nearest);
    }

    // The smaller of two, without the crease where they are alike.
    private static float SmoothMin(float a, float b, float over)
    {
        float h = Mathf.Max(0f, over - Mathf.Abs(a - b));
        return Mathf.Min(a, b) - (over > 0f ? h * h / (4f * over) : 0f);
    }

    // 0 to 1 at one slope but for its ends: less steep than Smooth.
    private static float Ramp(float t)
    {
        const float end = 0.16f;
        t = Mathf.Clamp01(t);
        return t < end ? t * t / (2f * end * (1f - end))
            : t > 1f - end ? 1f - (1f - t) * (1f - t) / (2f * end * (1f - end))
            : (t - end * 0.5f) / (1f - end);
    }

    private static void ShapeTerrain()
    {
        TerrainData data = terrain.terrainData;
        data.heightmapResolution = HeightRes;
        data.size = TerrainSize;

        Vector3 origin = new Vector3(CenterX - TerrainSize.x * 0.5f, GroundY - TerrainDepth, -TerrainSize.z * 0.5f);
        terrain.transform.position = origin;

        float[,] heights = new float[HeightRes, HeightRes];
        float step = TerrainSize.x / (HeightRes - 1);

        for (int iz = 0; iz < HeightRes; iz++)
        {
            float z = origin.z + iz * step;

            for (int ix = 0; ix < HeightRes; ix++)
            {
                float x = origin.x + ix * step;
                heights[iz, ix] = Mathf.Clamp01((Height(x, z) - origin.y) / TerrainSize.y);
            }
        }

        EaseBanks(heights, origin, step);
        data.SetHeights(0, 0, heights);
        terrain.heightmapPixelError = 3f;
        terrain.drawInstanced = true;
        terrain.basemapDistance = 400f;

        TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();

        if (terrainCollider != null)
        {
            terrainCollider.terrainData = data;
        }

        EditorUtility.SetDirty(data);
        float low = float.MaxValue, high = float.MinValue;

        for (float z = -WireZ1; z <= WireZ1; z += 3f)
        {
            for (float x = PlayArea.xMin; x <= PlayArea.xMax; x += 3f)
            {
                float natural = Height(x, z, true);
                if (Mathf.Abs(z) < 8f && x > CanalWestX - 2f && x < CanalEastX + 2f || Mathf.Abs(x - ViaductX) < 8f) continue;
                low = Mathf.Min(low, natural);
                high = Mathf.Max(high, natural);
            }
        }

        report.AppendLine("No man's land rolls from " + (low - GroundY).ToString("0.0") + " to " + (high - GroundY).ToString("+0.0") + " m");
        report.AppendLine("Terrain " + TerrainSize + " at " + origin + ", " + HeightRes + " samples (" + step.ToString("0.000") + " m apart)");
    }

    // What is still too steep to walk up in the front trenches (past the ends of their
    // walls, where shell holes cut into them) slides, as when players dig; boards and
    // trench walls hold what is behind them.
    private static void EaseBanks(float[,] heights, Vector3 origin, float step)
    {
        foreach (Trench trench in trenches)
        {
            if (!trench.easy)
            {
                continue;
            }

            int left = Mathf.FloorToInt((trench.bounds.xMin - origin.x) / step), bottom = Mathf.FloorToInt((trench.bounds.yMin - origin.z) / step);
            int across = Mathf.CeilToInt(trench.bounds.width / step) + 1, along = Mathf.CeilToInt(trench.bounds.height / step) + 1;
            var before = new float[along, across];
            var after = new float[along, across];
            var boards = new bool[along, across];
            var walls = new List<Vector3>();

            foreach ((FortificationType type, Team _, Vector2 at, float yaw) in wirePlans)
            {
                if (type == FortificationType.OldTrenchWall && trench.bounds.Contains(at)) walls.Add(new Vector3(at.x, at.y, yaw));
            }

            Vector2 At(int k, int i) => new Vector2(origin.x + (left + i) * step, origin.z + (bottom + k) * step);

            for (int k = 0; k < along; k++)
            {
                for (int i = 0; i < across; i++)
                {
                    Vector2 p = At(k, i);
                    after[k, i] = heights[bottom + k, left + i];
                    before[k, i] = Mathf.Max(after[k, i], Mathf.Clamp01((Height(p.x, p.y, true) - origin.y) / TerrainSize.y));

                    foreach (Trench other in trenches)
                    {
                        if (!other.lined || !other.bounds.Contains(p)) continue;
                        other.Nearest(p, out float distance, out float _);
                        boards[k, i] |= distance < other.linedFloor + 1.5f;
                    }
                }
            }

            DigRules.Slide(before, after, step, DigRules.WalkSlope / TerrainSize.y, (k, i, dk, di) =>
            {
                if (boards[k, i] || boards[k + dk, i + di]) return true;
                Vector2 p = At(k, i), q = At(k + dk, i + di);

                foreach (Vector3 wall in walls)
                {
                    if (Mathf.Abs(wall.x - p.x) < 3f && FortificationManager.TrenchWallBetween(wall, p.x, p.y, q.x, q.y)) return true;
                }

                return false;
            });

            for (int k = 0; k < along; k++)
            {
                for (int i = 0; i < across; i++) heights[bottom + k, left + i] = after[k, i];
            }
        }
    }

    // Grass, mud and dirt. No edge may run straight or stop short, or the
    // plan's rectangles show from the deploy map: each area is read at a point
    // pushed about by noise, fades out over several metres, and where covers
    // mix they break up into patches (Patchy).
    private static void PaintTerrain()
    {
        TerrainData data = terrain.terrainData;

        if (!AssetDatabase.IsValidFolder(LayerFolder))
        {
            AssetDatabase.CreateFolder("Assets/Data", "Map");
        }

        TerrainLayer grass = MakeLayer("Map_Grass", PackFolder + "/Terrain/Ground_02.terrainlayer", 7f);
        TerrainLayer mud = MakeLayer("Map_Mud", PackFolder + "/Terrain/Ground_01.terrainlayer", 6f);
        TerrainLayer dirt = MakeLayer("Map_Dirt", PackFolder + "/Terrain/Ground_03.terrainlayer", 5f);
        data.terrainLayers = new[] { grass, mud, dirt, WetLayer() };
        data.alphamapResolution = AlphaRes;

        float[,,] maps = new float[AlphaRes, AlphaRes, 4];
        float[,] hollows = Hollows(data);
        Vector3 origin = terrain.transform.position;

        for (int az = 0; az < AlphaRes; az++)
        {
            float z = origin.z + (az + 0.5f) / AlphaRes * TerrainSize.z;

            for (int ax = 0; ax < AlphaRes; ax++)
            {
                float x = origin.x + (ax + 0.5f) / AlphaRes * TerrainSize.x;
                Vector2 p = new Vector2(x, z);

                // Where the big areas are read, and how ragged the narrow
                // ones are here (-1..1).
                Vector2 w = new Vector2(
                    x + 9f * Fbm(x + 2100f, z + 2100f, 0.02f, 2) + 2.5f * Fbm(x + 2500f, z + 2500f, 0.11f, 2),
                    z + 9f * Fbm(x - 2100f, z + 2300f, 0.02f, 2) + 2.5f * Fbm(x - 2500f, z + 2700f, 0.11f, 2));
                float ragged = Fbm(x + 3300f, z + 3300f, 0.17f, 3);

                // Churned mud between the lines, grass behind them and on the farm.
                // The front goes on past both ends of the map.
                // Worst in the middle, thinning out over more than 100 m and
                // in drifts, so nothing shows where the map ends.
                float farX = w.x + 34f * Fbm(x + 5100f, z + 5100f, 0.011f, 3);
                float farZ = Mathf.Abs(w.y + 16f * Fbm(x + 5700f, z + 5300f, 0.014f, 3));
                float middle = Smooth(-170f, 10f, farX) * Smooth(220f, 60f, farX);
                float drifts = Fbm(x + 6100f, z + 6300f, 0.016f, 3);
                float war = Smooth(FrontZ + 34f, FrontZ - 14f, farZ) * Mathf.Clamp(Mathf.Lerp(0.5f, 0.95f, middle) + 0.45f * drifts, 0.15f, 1f);
                float noise = Mathf.PerlinNoise(x * 0.05f + 300f, z * 0.05f + 300f);
                float m = war * Mathf.Lerp(0.5f, 1f, noise);
                float g = 1f - m;
                float d = 0.55f * Smooth(16f, -9f, DistanceOutside(Village, w));

                d = Mathf.Max(d, 0.45f * Smooth(HamletRadius + 7f, HamletRadius - 9f, Vector2.Distance(w, HamletCenter)));

                foreach (Zone zone in calmZones)
                {
                    if (!zone.isRect && zone.radius >= 12f)
                    {
                        d = Mathf.Max(d, 0.6f * Smooth(zone.radius + 3f, zone.radius - 6f, Vector2.Distance(w, zone.center)));
                    }
                }

                foreach (Crater c in craters)
                {
                    float u = Vector2.Distance(p, c.center) / c.radius + ragged * 0.25f;

                    if (u < 1.55f)
                    {
                        m = Mathf.Max(m, 0.85f * Smooth(1.55f, 0.8f, u));
                    }
                }

                // Wet earth along the brook.
                if (Mathf.Abs(z) < 28f && BrookOpen(x) > 0.5f && (x < CanalWestX || x > CanalEastX - 4f))
                {
                    float bank = BrookDistance(x, z) + ragged * 1.1f;
                    m = Mathf.Max(m, 0.95f * Smooth(BrookTop + 1.6f, BrookFloor + 0.4f, bank));
                }

                foreach (Trench trench in trenches)
                {
                    if (!trench.bounds.Contains(p)) continue;
                    trench.Nearest(p, out float distance, out float along, true);
                    float reach = trench.halfTop + trench.bermWidth * 0.8f;

                    distance += ragged * 1.3f;

                    if (distance < reach + 1.4f)
                    {
                        d = Mathf.Max(d, Smooth(reach + 1.4f, reach - 1.7f, distance) * Mathf.Max(0.35f, trench.DepthFactor(along)));
                    }
                }

                // Bare earth in and round the bunkers (the ground is their
                // floor).
                foreach (Vector2 bunker in bunkerSpots)
                {
                    float bx = Mathf.Abs(p.x - bunker.x);
                    float bz = Mathf.Abs(p.y - bunker.y);

                    if (bx < 12f && bz < 10f)
                    {
                        // Rounded off, and all of the floor (6 x 4) bare.
                        float u = Mathf.Pow(Mathf.Pow(bx / 7.2f, 4f) + Mathf.Pow(bz / 5.2f, 4f), 0.25f);
                        d = Mathf.Max(d, Smooth(1.5f + ragged * 0.25f, 0.97f, u));
                    }
                }

                // Worn track in the middle, trodden mud along both sides.
                float road = RoadDistance(p) + ragged * 1.5f;
                float lane = LaneDistance(p) + ragged * 1.2f;
                d = Mathf.Max(d, 1f - Smooth(2f, 5.5f, road));
                d = Mathf.Max(d, 0.9f * (1f - Smooth(1.2f, 4f, lane)));
                m = Mathf.Max(m, 0.5f * (1f - Smooth(3f, 12f, Mathf.Min(road, lane + 1.5f) + ragged * 2f)));

                // The canal's mud goes up over its edges.
                float canal = CanalAcross(x + ragged * 0.8f, z + ragged * 0.8f);
                m = Mathf.Max(m, Mathf.Max(canal, 0.75f * Smooth(9f, 0f, DistanceOutside(CanalCut, w))));
                d *= 1f - canal;

                float patches = 0.5f + 0.5f * Fbm(x + 4100f, z + 4100f, 0.075f, 3);
                d = Patchy(d, patches);
                m = Patchy(m, 0.5f + 0.5f * Fbm(x - 4100f, z + 4700f, 0.06f, 3));
                g = Mathf.Max(0.001f, 1f - m);
                g *= 1f - d;
                m *= 1f - d;
                float sum = g + m + d;
                float wet = WetShare(x, z, hollows[az, ax], m / sum, d / sum), left = (1f - wet) / sum;
                maps[az, ax, 0] = g * left;
                maps[az, ax, 1] = m * left;
                maps[az, ax, 2] = d * left;
                maps[az, ax, 3] = wet;
            }
        }

        data.SetAlphamaps(0, 0, maps);
        EditorUtility.SetDirty(data);
    }

    private static Rect CanalCut => Rect.MinMaxRect(CanalWestX, CanalZ - CanalHalfBed - CanalBank, CanalEastX, CanalZ + CanalHalfBed + CanalBank);

    // A half-and-half mix becomes patches of one and the other; all or
    // nothing stays as it is.
    private static float Patchy(float share, float noise)
    {
        return Mathf.Clamp01(share + (noise - 0.5f) * 4.5f * share * (1f - share));
    }

    private static TerrainLayer MakeLayer(string name, string sourcePath, float tile)
    {
        string path = LayerFolder + "/" + name + ".terrainlayer";
        TerrainLayer source = AssetDatabase.LoadAssetAtPath<TerrainLayer>(sourcePath);
        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);

        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, path);
        }

        if (source != null)
        {
            layer.diffuseTexture = source.diffuseTexture;
            layer.normalMapTexture = source.normalMapTexture;
            layer.normalScale = source.normalScale;
            layer.metallic = source.metallic;
            layer.smoothness = source.smoothness;
        }

        layer.tileSize = new Vector2(tile, tile);
        EditorUtility.SetDirty(layer);
        return layer;
    }

    // ---------------------------------------------------------------- props

    private static void PlaceProps(Transform root)
    {
        var groups = new Dictionary<string, Transform>();
        int count = 0;
        int missing = 0;

        Transform Group(string name)
        {
            if (!groups.TryGetValue(name, out Transform group))
            {
                group = new GameObject(name).transform;
                group.SetParent(root, false);
                groups[name] = group;
            }

            return group;
        }

        foreach (var item in planned)
        {
            if (Instantiate(item.prefab, Group(item.group), item.at, item.yaw, item.scale, item.sink, item.align, 0f) == null)
            {
                missing++;
            }
            else
            {
                count++;
            }
        }

        // Telegraph poles, planned with a lean.
        foreach (var tilted in tiltedPlans)
        {
            if (Instantiate(tilted.prefab, Group("Farm"), tilted.at, tilted.yaw, 1f, tilted.sink, 0f, tilted.tilt) != null) count++;
        }

        count += ScatterTrees(Group("Woods"), Group("No Man's Land"), Group("Camps"), Group("Farm"), Group("Map Edge"));
        count += ScatterDebris(Group("No Man's Land"));
        count += PlaceFarCountry(Group("Far Country"));
        report.AppendLine("Props placed: " + count + (missing > 0 ? " (" + missing + " prefabs not found)" : ""));
    }

    private static readonly List<(string prefab, Vector2 at, float yaw, float sink, float tilt)> tiltedPlans =
        new List<(string, Vector2, float, float, float)>();

    private static int ScatterTrees(Transform woods, Transform noMansLand, Transform camps, Transform farm, Transform edge)
    {
        string[] tall =
        {
            "Env_Tree_Dead_02", "Env_Tree_Dead_03", "Env_Tree_Dead_04", "Env_Tree_Dead_05", "Env_Tree_Dead_06",
            "Env_Tree_Dead_07", "Env_Tree_Dead_08", "Env_Tree_Dead_09", "Env_Tree_Dead_10"
        };
        int count = 0;

        // Shattered wood on the west flank.
        float woodsZ = WireZ1 - 4f;
        count += Scatter(woods, 180, 3.2f, () => new Vector2(Rand(-52f, 10f), Rand(-woodsZ, woodsZ)),
            () => (Pick(tall), Rand(1.4f, 2.4f)), 1.2f);
        count += Scatter(woods, 42, 2.5f, () => new Vector2(Rand(-52f, 10f), Rand(-woodsZ, woodsZ)),
            () => ("Env_Tree_Dead_01", Rand(1.5f, 2.6f)), 0.8f);
        count += Scatter(woods, 34, 3f, () => new Vector2(Rand(-52f, 10f), Rand(-woodsZ, woodsZ)),
            () => ("Env_Tree_Log_01", Rand(1.5f, 2.8f)), 1.2f);
        count += Scatter(woods, 20, 3f, () => new Vector2(Rand(-52f, 10f), Rand(-woodsZ, woodsZ)),
            () => (Pick("Env_Tree_Shards_01", "Env_Tree_Shards_02"), Rand(1.2f, 2f)), 1f);

        // A few survivors in no-man's land and round the camps and farm.
        count += Scatter(noMansLand, 48, 6f, () => new Vector2(Rand(-45f, 140f), Rand(16f, WireZ1 - 4f) * (Rand(0f, 1f) < 0.5f ? 1f : -1f)),
            () => (Pick(tall), Rand(1.3f, 2.2f)), 1.5f);
        count += Scatter(camps, 36, 6f, () => new Vector2(Rand(-50f, 140f), Rand(FrontZ + 14f, SpawnZ + 11f) * (Rand(0f, 1f) < 0.5f ? 1f : -1f)),
            () => (Pick(tall), Rand(1.5f, 2.5f)), 2f);
        count += Scatter(farm, 30, 5f, () => new Vector2(Rand(98f, 142f), Rand(-(WireZ1 - 4f), WireZ1 - 4f)),
            () => (Pick(tall), Rand(1.5f, 2.6f)), 1.5f);

        // Rock outcrops and a few dead trees round the line, kept thin so
        // the country beyond can be seen (PlaceFarCountry dresses it).
        count += PlaceEdgeRocks(edge);
        count += Scatter(edge, 60, 9f, () => EdgePoint(2f, 60f), () => (Pick(tall), Rand(1.8f, 3f)), 2f, true);
        count += Scatter(edge, 30, 5f, () => EdgePoint(-4f, 40f), () => (Pick("Env_Tree_Log_01", "Env_Tree_Shards_01", "Env_Tree_Shards_02"), Rand(1.5f, 2.5f)), 1.5f, true);

        return count;
    }

    private static int ScatterDebris(Transform parent)
    {
        int count = 0;
        System.Func<Vector2> noMansLand = () => new Vector2(Rand(-48f, 140f), Rand(14f, WireZ1 - 4f) * (Rand(0f, 1f) < 0.5f ? 1f : -1f));

        count += Scatter(parent, 18, 6f, noMansLand, () => (Pick("Env_Rock_01", "Env_Rock_02"), Rand(0.6f, 1f)), 3f);
        count += Scatter(parent, 32, 4f, noMansLand, () => (Pick("Env_Small_Rocks_01", "Env_Small_Rocks_02", "Env_Small_Rocks_03"), Rand(1f, 1.6f)), 1.5f);
        count += Scatter(parent, 30, 5f, noMansLand, () => (Pick("Env_Mound_01", "Env_Mound_02", "Env_Mound_03", "Env_Mound_Dirt_01"), Rand(0.8f, 1.3f)), 3f);
        count += Scatter(parent, 20, 4f, noMansLand, () => (Pick("Prop_Iron_Sheet_01", "Prop_Iron_Sheet_02", "Prop_Iron_Sheet_03", "Prop_Iron_Sheet_04"), 1f), 1.5f);
        count += Scatter(parent, 16, 4f, noMansLand, () => (Pick("Prop_Plank_01", "Prop_Log_01", "Prop_Log_02", "Prop_Log_03"), Rand(1f, 1.5f)), 1.5f);
        count += Scatter(parent, 12, 4f, noMansLand, () => (Pick("Prop_Shell_01", "Prop_Shell_02", "Prop_Shell_03"), 1f), 0.5f);
        return count;
    }

    private static int Scatter(Transform parent, int wanted, float spacing, System.Func<Vector2> where,
        System.Func<(string prefab, float scale)> what, float footprint, bool outsidePlayArea = false)
    {
        int placed = 0;

        for (int attempt = 0; attempt < wanted * 40 && placed < wanted; attempt++)
        {
            Vector2 p = where();

            if (!outsidePlayArea && EdgeDistance(p) > -2f)
            {
                continue;
            }

            if (!IsFree(p, footprint) || NearTrench(p, 3f) || RoadDistance(p) < 4f || LaneDistance(p) < 3f || InCrater(p) || NearWire(p, 2f)
                || !Spaced(p, spacing))
            {
                continue;
            }

            (string prefab, float scale) = what();

            if (Instantiate(prefab, parent, p, Rand(0f, 360f), scale, 0.1f, 0.4f, Rand(-6f, 6f)) != null)
            {
                occupied.Add(new Vector3(p.x, p.y, footprint));
                placed++;
            }
        }

        return placed;
    }

    private static GameObject Instantiate(string prefabName, Transform parent, Vector2 at, float yaw, float scale, float sink,
        float align, float tilt)
    {
        GameObject prefab = LoadPrefab(prefabName);

        if (prefab == null)
        {
            report.AppendLine("  missing prefab " + prefabName);
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Vector3 position = new Vector3(at.x, GroundAt(at.x, at.y) - sink, at.y);
        Quaternion rotation = Quaternion.Euler(tilt, yaw, tilt * 0.5f);

        if (align > 0f)
        {
            Vector3 normal = Vector3.Slerp(Vector3.up, GroundNormal(at.x, at.y), align);
            rotation = Quaternion.FromToRotation(Vector3.up, normal) * rotation;
        }

        instance.transform.SetPositionAndRotation(position, rotation);
        instance.transform.localScale = Vector3.one * scale;

        // Fences twice as thick as the pack's (local z is their thickness).
        if (prefab.name.StartsWith("Prop_Fence"))
        {
            instance.transform.localScale = Vector3.Scale(instance.transform.localScale, new Vector3(1f, 1f, 2f));
        }

        EnsureColliders(instance);
        return instance;
    }

    // ---------------------------------------------------------------- collision

    // Every LOD group needs a collider on its most detailed level; renderers
    // outside LOD groups need a collider on themselves or a parent. Adds
    // mesh colliders where the prefab has none. Returns how many were added.
    private static int EnsureColliders(GameObject instance)
    {
        int added = 0;
        var covered = new HashSet<Renderer>();

        foreach (LODGroup group in instance.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = group.GetLODs();

            foreach (LOD lod in lods)
            {
                foreach (Renderer r in lod.renderers)
                {
                    if (r != null) covered.Add(r);
                }
            }

            if (lods.Length == 0)
            {
                continue;
            }

            if (HasSolidCollider(group.gameObject))
            {
                // Some pack prefabs ship a collider on every level of detail;
                // together they narrow doors and windows to the coarsest
                // mesh. Keep only the detailed one.
                bool lod0Solid = false;

                foreach (Renderer r in lods[0].renderers)
                {
                    if (r != null && r.GetComponent<Collider>() != null && !r.GetComponent<Collider>().isTrigger) lod0Solid = true;
                }

                if (lod0Solid)
                {
                    var keep = new HashSet<Renderer>(lods[0].renderers);

                    for (int i = 1; i < lods.Length; i++)
                    {
                        foreach (Renderer r in lods[i].renderers)
                        {
                            if (r == null || keep.Contains(r)) continue;

                            foreach (Collider c in r.GetComponents<Collider>())
                            {
                                if (!c.isTrigger) Object.DestroyImmediate(c);
                            }
                        }
                    }
                }

                continue;
            }

            foreach (Renderer r in lods[0].renderers)
            {
                added += AddMeshCollider(r);
            }
        }

        foreach (MeshRenderer r in instance.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (covered.Contains(r))
            {
                continue;
            }

            bool hasCollider = false;

            for (Transform t = r.transform; t != null && !hasCollider; t = t == instance.transform ? null : t.parent)
            {
                foreach (Collider c in t.GetComponents<Collider>())
                {
                    if (!c.isTrigger) hasCollider = true;
                }
            }

            if (!hasCollider)
            {
                added += AddMeshCollider(r);
            }
        }

        return added;
    }

    // Practice dummies and the like are built from pack characters but have
    // their own hitboxes: leave anything with scripts or a skinned body alone.
    private static bool HasGameplayParts(GameObject go)
    {
        if (go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null || go.GetComponentInChildren<Animator>(true) != null)
        {
            return true;
        }

        foreach (MonoBehaviour behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour != null && !(behaviour.GetType().Namespace ?? "").StartsWith("UnityEngine"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasSolidCollider(GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
        {
            if (!c.isTrigger) return true;
        }

        return false;
    }

    private static int AddMeshCollider(Renderer renderer)
    {
        MeshFilter filter = renderer.GetComponent<MeshFilter>();

        if (filter == null || filter.sharedMesh == null || renderer.GetComponent<Collider>() != null)
        {
            return 0;
        }

        MeshCollider collider = renderer.gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = filter.sharedMesh;
        return 1;
    }

    // WW1 pack pieces already in the scene (the village), some of which were
    // placed from prefabs that have no colliders at all.
    private static int AddMissingCollidersToScene(GameObject generatedRoot)
    {
        int added = 0;
        var fixedNames = new List<string>();

        foreach (GameObject root in generatedRoot.scene.GetRootGameObjects())
        {
            if (root == generatedRoot || root.name == MapHandEdits.PreviousName)
            {
                continue;
            }

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                {
                    continue;
                }

                string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);

                if (source == null || !source.StartsWith(PackFolder) || HasGameplayParts(t.gameObject))
                {
                    continue;
                }

                int n = EnsureColliders(t.gameObject);

                if (n > 0)
                {
                    added += n;
                    fixedNames.Add(t.name);
                }
            }
        }

        if (fixedNames.Count > 0)
        {
            report.AppendLine("  colliders added to: " + string.Join(", ", fixedNames));
        }

        return fixedNames.Count;
    }

    // Counts the placed pieces without a solid collider, and drops a ray
    // from above onto each one to check physics really hits it (thin pieces
    // like wire can let a single ray through a gap, so that count is a guide).
    // Walk the crossings: the highest terrain or bridge surface every 0.25 m
    // along each, and the biggest step and steepest metre on the way. A
    // CharacterController climbs steps up to its stepOffset (0.3-0.4 m).
    private static void CheckWalks(Transform root)
    {
        Transform bridges = root.Find("Bridges");
        (string name, Vector2 from, Vector2 to)[] walks =
        {
            ("main bridge", new Vector2(MainBridgeX - 0.8f, -24f), new Vector2(MainBridgeX - 0.8f, 24f)),
            ("west bridge", new Vector2(WestBridgeX, -24f), new Vector2(WestBridgeX, 24f)),
            ("viaduct north ramp", new Vector2(ViaductX, ViaductEndZ - 14f), new Vector2(ViaductX, ViaductEndZ + ViaductRampLength + 0.5f)),
            ("viaduct south ramp", new Vector2(ViaductX, -ViaductEndZ + 14f), new Vector2(ViaductX, -ViaductEndZ - ViaductRampLength - 0.5f)),
            ("road over the brook", new Vector2(RoadX(-28f), -28f), new Vector2(RoadX(-4f), -4f)),
            ("through the brook, west", new Vector2(-45f, 2f), new Vector2(-45f, 22f)),
            ("through the brook, east", new Vector2(134f, -20f), new Vector2(134f, 2f)),
            ("footbridge, west", new Vector2(FootbridgeX[0], BrookZ(FootbridgeX[0]) - 6f), new Vector2(FootbridgeX[0], BrookZ(FootbridgeX[0]) + 6f)),
            ("footbridge, east", new Vector2(FootbridgeX[1], BrookZ(FootbridgeX[1]) - 6f), new Vector2(FootbridgeX[1], BrookZ(FootbridgeX[1]) + 6f)),
            ("out at the head of the canal", new Vector2(20f, 1.5f), new Vector2(10f, 7f)),
            ("out of the Allied spawn trench", new Vector2(45f, SpawnZ), new Vector2(45f, SpawnZ - 24f)),
            ("out of the Central spawn trench", new Vector2(45f, -SpawnZ), new Vector2(45f, -SpawnZ + 24f)),
            ("up to the Allied guns", new Vector2(14.5f, 198.1f), new Vector2(23f, 198.7f))
        };

        foreach (var walk in walks)
        {
            float length = Vector2.Distance(walk.from, walk.to);
            float step = 0f, slope = 0f, top = float.MinValue;
            float? last = null;
            var heights = new List<float>();
            bool gap = false;

            for (float t = 0f; t <= length; t += 0.25f)
            {
                Vector2 p = Vector2.Lerp(walk.from, walk.to, t / length);
                float best = float.MinValue;

                foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(p.x, 40f, p.y), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool ground = hit.collider is TerrainCollider || (bridges != null && hit.collider.transform.IsChildOf(bridges));
                    if (ground) best = Mathf.Max(best, hit.point.y);
                }

                if (best == float.MinValue)
                {
                    gap = true;
                    continue;
                }

                if (last.HasValue) step = Mathf.Max(step, Mathf.Abs(best - last.Value));
                last = best;
                heights.Add(best);
                top = Mathf.Max(top, best);
            }

            for (int i = 4; i < heights.Count; i++)
            {
                slope = Mathf.Max(slope, Mathf.Atan(Mathf.Abs(heights[i] - heights[i - 4])) * Mathf.Rad2Deg);
            }

            report.AppendLine("Walk " + walk.name + ": biggest step " + step.ToString("0.00") + " m, steepest metre " + slope.ToString("0")
                + " deg, top " + (top - GroundY).ToString("0.00") + " m above the ground" + (gap ? " (GAP: no ground somewhere)" : ""));
        }
    }

    // How high a man can be under each kind of bridge (he needs 2 m), along the
    // middle of its arch: from the middle to 3 m aside, or as far as it is open.
    private static void CheckArches()
    {
        foreach ((string name, float x, float z) in new[] { ("viaduct", ViaductX, ViaductSpacing), ("viaduct over the canal", ViaductX, 0f),
                     ("main bridge", MainBridgeX, CanalZ), ("west bridge", WestBridgeX, CanalZ) })
        {
            var line = new StringBuilder("Under the " + name + ":");

            for (float aside = -3f; aside <= 3f; aside += 1f)
            {
                float ground = GroundAt(x, z + aside);
                bool roof = Physics.Raycast(new Vector3(x, ground + 0.3f, z + aside), Vector3.up, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore);
                line.Append(' ').Append(roof ? (hit.point.y - ground).ToString("0.0") : "-");
            }

            report.AppendLine(line.Append(" m").ToString());
        }
    }

    private static void CheckCollision(Transform root)
    {
        int pieces = 0;
        int solid = 0;
        int rayHits = 0;
        var unsolid = new List<string>();
        var missed = new List<string>();

        foreach (Transform group in root)
        {
            // Gameplay wire: the server builds it, colliders and all, at
            // the start of each round. Only markers live in the scene.
            if (group.name == "Wire" || group.name == "Trench Walls" || group.name == "Barricades" || group.name == "Objective B Spawns")
            {
                continue;
            }

            foreach (Transform piece in group)
            {
                if (piece.name.Contains(" Water") || IsLooseShell(piece.name))
                {
                    continue;   // water is walked through
                }

                pieces++;

                if (HasSolidCollider(piece.gameObject))
                {
                    solid++;
                }
                else
                {
                    unsolid.Add(piece.name);
                }

                Renderer[] renderers = piece.GetComponentsInChildren<Renderer>();

                if (renderers.Length == 0)
                {
                    continue;
                }

                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

                bool hitPiece = false;

                foreach (RaycastHit hit in Physics.RaycastAll(bounds.center + Vector3.up * 30f, Vector3.down, 40f,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(piece))
                    {
                        hitPiece = true;
                        break;
                    }
                }

                if (hitPiece)
                {
                    rayHits++;
                }
                else
                {
                    missed.Add(piece.name);
                }
            }
        }

        report.AppendLine("Collision: " + solid + "/" + pieces + " pieces have solid colliders, a ray from above hits " +
            rayHits + "/" + pieces + (unsolid.Count > 0 ? " (no collider: " + string.Join(", ", unsolid) + ")" : ""));
        report.AppendLine("  ray went past: " + string.Join(", ", missed));
    }

    // ---------------------------------------------------------------- scene

    private static void MoveSpawnAreas()
    {
        // Spawn points in the middle of the spawn trench, on its floor: either side of
        // the ramp the road starts from, and in the traverses next to it.
        float[] pointX = { 28.6f, 30.8f, 40f, 50f, 59.2f, 61.4f };

        foreach (TeamSpawnArea area in Object.FindObjectsByType<TeamSpawnArea>(FindObjectsInactive.Include))
        {
            int side = area.team == Team.CentralPowers ? -1 : 1;
            float z = SpawnZ * side;
            area.transform.SetPositionAndRotation(new Vector3(CenterX, GroundAt(CenterX, z) + 0.1f, z),
                Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f));
            EditorUtility.SetDirty(area.transform);

            string prefix = area.transform.childCount > 0 ? area.transform.GetChild(0).name : area.name + "Point_1";
            prefix = prefix.Substring(0, prefix.LastIndexOf('_') + 1);

            while (area.transform.childCount < pointX.Length)
            {
                var point = new GameObject(prefix + (area.transform.childCount + 1));
                point.transform.SetParent(area.transform, false);
                Undo.RegisterCreatedObjectUndo(point, "Spawn point");
            }

            var points = new StringBuilder();

            for (int i = 0; i < area.transform.childCount; i++)
            {
                Transform child = area.transform.GetChild(i);
                float x = pointX[i % pointX.Length], zThere = TrenchFrame(spawnTrenchBySide[side], x, side).origin.y;
                child.SetPositionAndRotation(new Vector3(x, GroundAt(x, zThere) + 0.1f, zThere), area.transform.rotation);
                EditorUtility.SetDirty(child);
                points.Append(" " + child.position.ToString("0.0"));
            }

            report.AppendLine(area.name + " in the spawn trench, points" + points);
        }
    }

    // The test range that stood where the small village is now: kept, but
    // switched off, under one object the user can delete or turn back on.
    private static void MoveOldPracticeRange()
    {
        string[] names =
        {
            "Cube", "Cube (1)", "Cube (2)", "Cube (3)", "Cube (4)", "Cube (5)", "Cube (6)", "Cube (7)", "Cube (8)",
            "Target_DamageTest", "Allied Target", "Central Target", "Allied Target 100 Meters", "Allied Target Objective"
        };
        const string holderName = "Old Practice Range (disabled)";
        GameObject holder = null;
        var moved = new List<string>();

        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == holderName)
            {
                holder = root;
            }
        }

        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (System.Array.IndexOf(names, root.name) < 0)
            {
                continue;
            }

            if (holder == null)
            {
                holder = new GameObject(holderName);
            }

            root.transform.SetParent(holder.transform, true);
            moved.Add(root.name);
        }

        if (holder != null)
        {
            holder.SetActive(false);
            report.AppendLine("Old practice range: " + (moved.Count > 0 ? "moved " + string.Join(", ", moved) : "already moved")
                + " into the disabled \"" + holderName + "\"");
        }
    }

    // Gameplay wire and trench walls: markers the server turns into real
    // structures at the start of every round. Each marker carries an
    // editor-only copy of the model so the map reads right in the Scene
    // view; it removes itself when the game runs. Trench walls sit with
    // their base on the dig floor (maxDigDepth below the trench floor).
    private static void PlaceWire(Transform root)
    {
        Transform group = new GameObject("Wire").transform;
        group.SetParent(root, false);
        Transform wallGroup = new GameObject("Trench Walls").transform;
        wallGroup.SetParent(root, false);
        FortificationVisuals visuals = FortificationVisuals.Load();
        TerrainDigManager dig = Object.FindAnyObjectByType<TerrainDigManager>(FindObjectsInactive.Include);
        float digDepth = dig != null ? dig.maxDigDepth : 1f;
        int low = 0, high = 0, walls = 0, other = 0;

        foreach (var plan in wirePlans)
        {
            if (LaneDistance(plan.at) < 3f)
            {
                continue;
            }

            bool wall = FortificationManager.IsTrenchWall(plan.type);
            Vector2 at = plan.at;

            if (plan.type == FortificationType.LowWire || plan.type == FortificationType.HighWire)
            {
                at = OnFirmGround(plan.at, plan.yaw, plan.type, out float air);
                if (air > 0.6f) continue;     // no room for it there
            }

            float y = GroundAt(at.x, at.y);

            if (wall)
            {
                Vector3 along = Quaternion.Euler(0f, plan.yaw, 0f) * Vector3.right;
                y = dig != null
                    ? dig.DigLimitY(new Vector3(plan.at.x, y, plan.at.y), along, FortificationManager.TrenchWallHalfLength, terrain)
                    : y - digDepth;
            }
            var marker = new GameObject((plan.team == Team.AlliedPowers ? "Allied " : "Central ") + plan.type);
            marker.transform.SetParent(wall ? wallGroup : group, false);
            marker.transform.SetPositionAndRotation(new Vector3(at.x, y, at.y), Quaternion.Euler(0f, plan.yaw, 0f));
            MapFortification fortification = marker.AddComponent<MapFortification>();
            fortification.type = plan.type;
            fortification.team = plan.team;

            GameObject prefab = visuals != null ? visuals.GetPrefab(plan.type, marker.transform.position) : null;

            if (prefab != null)
            {
                GameObject preview = (GameObject)Object.Instantiate(prefab, marker.transform, false);
                preview.name = "Preview (editor only)";
                preview.tag = "EditorOnly";

                if (plan.type == FortificationType.HighWire)
                {
                    preview.transform.localScale *= 1.3f;
                }
                else if (plan.type == FortificationType.DuckBoards)
                {
                    preview.transform.localScale = Vector3.Scale(preview.transform.localScale, new Vector3(2f, 1f, 1f));
                }

                foreach (Collider c in preview.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

                if (wall && walls == 0)
                {
                    Bounds b = new Bounds(preview.transform.position, Vector3.zero);
                    foreach (Renderer r in preview.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    report.AppendLine("  trench wall model: " + b.size.ToString("0.00") + ", bottom " + (b.min.y - marker.transform.position.y).ToString("0.00")
                        + " m from its pivot, top " + (b.max.y - GroundAt(plan.at.x, plan.at.y)).ToString("0.00") + " m above the ground at the wall");
                }
                foreach (Rigidbody b in preview.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(b);
            }

            if (wall) walls++; else if (plan.type == FortificationType.HighWire) high++; else if (plan.type == FortificationType.LowWire) low++; else other++;
        }

        report.AppendLine("Gameplay wire: " + low + " low + " + high + " high; trench walls: " + walls + ", sandbags, duckboards and fire steps: " + other
            + " (walls on the dig limit, " + digDepth + " m under flat ground; built by the server each round)");
    }

    // Three objectives, letters north to south: the Allied front trench (A),
    // the village point nearest the middle (B) and the Central front trench
    // (C). Each team starts holding its own front trench.
    private static void SetUpObjectives(UnityEngine.SceneManagement.Scene scene)
    {
        var village = new List<ObjectiveCaptureZone>();
        ObjectiveCaptureZone alliedTrench = null, centralTrench = null;

        foreach (ObjectiveCaptureZone zone in Object.FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include))
        {
            float z = zone.transform.position.z;

            if (z > 50f) alliedTrench = zone;
            else if (z < -50f) centralTrench = zone;
            else village.Add(zone);
        }

        if (village.Count == 0)
        {
            report.AppendLine("No village objectives found; objectives left alone");
            return;
        }

        // One point in the village: the one nearest the middle of the map.
        // The others go; anything that pointed at them (HUD markers, the
        // ticket manager's list) is pointed at the one that stays.
        village.Sort((a, b) => Mathf.Abs(a.transform.position.z).CompareTo(Mathf.Abs(b.transform.position.z)));
        ObjectiveCaptureZone keep = village[0];
        var dropped = new List<string>();

        for (int i = 1; i < village.Count; i++)
        {
            ObjectiveCaptureZone gone = village[i];

            foreach (ObjectiveUI marker in Object.FindObjectsByType<ObjectiveUI>(FindObjectsInactive.Include))
            {
                if (marker.objective == gone)
                {
                    marker.objective = keep;
                    EditorUtility.SetDirty(marker);
                    report.AppendLine("  HUD marker " + marker.name + " now shows the village point");
                }
            }

            dropped.Add(gone.name + " " + gone.transform.position.ToString("0"));
            Undo.DestroyObjectImmediate(gone.gameObject);
        }

        if (dropped.Count > 0)
        {
            report.AppendLine("Village objectives removed: " + string.Join(", ", dropped));
        }

        SetLetter(keep, "B");

        // B is the main bridge over the canal: the zone covers the deck, both
        // bridgeheads and the canal bed under it. Each team spawns on its own
        // bank (a ring round the centre would drop players into the canal).
        keep.transform.position = new Vector3(MainBridgeX, GroundY, CanalZ);
        keep.transform.localScale = Vector3.one * 22f;
        Transform spawns = new GameObject("Objective B Spawns").transform;
        spawns.SetParent(GameObject.Find(RootName).transform, false);
        keep.dugoutMargin = 14f;    // nothing but canal in it: the quays on both sides
        keep.alliedSpawnPoints = MakeBridgeheadSpawns(spawns, 1);
        keep.centralSpawnPoints = MakeBridgeheadSpawns(spawns, -1);
        EditorUtility.SetDirty(keep);
        report.AppendLine("B on the main bridge, spawns: " + keep.alliedSpawnPoints.Length + " Allied (north bank), "
            + keep.centralSpawnPoints.Length + " Central (south bank)");
        alliedTrench = SetUpTrenchObjective(alliedTrench, keep, 1, "A");
        centralTrench = SetUpTrenchObjective(centralTrench, keep, -1, "C");

        TeamTicketManager tickets = Object.FindAnyObjectByType<TeamTicketManager>(FindObjectsInactive.Include);

        if (tickets != null)
        {
            tickets.objectives = new[] { alliedTrench, keep, centralTrench };
            EditorUtility.SetDirty(tickets);
        }

        // A copied NetworkObject shares the original's scene id; give every
        // duplicate a fresh one (Fish-Net's own editor routine).
        var method = typeof(FishNet.Object.NetworkObject).GetMethod("CreateSceneId",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        object[] args = { scene, false, 0 };

        if (method != null)
        {
            method.Invoke(null, args);
            report.AppendLine("Objective scene ids regenerated: " + args[2]);
        }
        else
        {
            report.AppendLine("WARNING: NetworkObject.CreateSceneId not found; run Fish-Networking > Utility > Reserialize NetworkObjects");
        }

        var summary = new StringBuilder("Objectives:");

        foreach (ObjectiveCaptureZone zone in Object.FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include))
        {
            summary.Append(" " + zone.objectiveLetter + "=" + zone.name + " " + zone.controllingTeam + " "
                + zone.transform.position.ToString("0") + " [" + zone.GetComponent<Collider>().GetType().Name
                + " colliders " + zone.GetComponents<Collider>().Length + "];");
        }

        report.AppendLine(summary.ToString());
    }

    private static void SetLetter(ObjectiveCaptureZone zone, string letter)
    {
        zone.objectiveLetter = letter;
        zone.objectiveName = "Objective " + letter;
        zone.gameObject.name = "ObjectiveZone_" + letter;
        EditorUtility.SetDirty(zone);
        EditorUtility.SetDirty(zone.gameObject);
    }

    // A box over the middle of the front trench (both bays and the traverse
    // behind them, x 20-70), copied from a village objective the first time.
    private static ObjectiveCaptureZone SetUpTrenchObjective(ObjectiveCaptureZone zone, ObjectiveCaptureZone template, int side, string letter)
    {
        if (zone == null)
        {
            GameObject copy = Object.Instantiate(template.gameObject);
            Undo.RegisterCreatedObjectUndo(copy, "Trench objective");
            zone = copy.GetComponent<ObjectiveCaptureZone>();
        }

        GameObject go = zone.gameObject;
        go.transform.SetPositionAndRotation(new Vector3(CenterX, GroundY, (FrontZ + 2f) * side), Quaternion.identity);
        go.transform.localScale = new Vector3(50f, 8f, 18f);

        BoxCollider box = go.GetComponent<BoxCollider>();

        if (box == null)
        {
            box = go.AddComponent<BoxCollider>();
        }

        box.isTrigger = true;
        box.size = Vector3.one;
        box.center = Vector3.zero;

        foreach (SphereCollider sphere in go.GetComponents<SphereCollider>())
        {
            Object.DestroyImmediate(sphere);
        }

        foreach (SphereCollider sphere in go.GetComponents<SphereCollider>())
        {
            sphere.enabled = false;
            report.AppendLine("WARNING: could not remove the sphere collider on " + go.name + "; disabled it");
        }

        // No see-through marker over the trench: from inside a 50 m box it
        // is a glowing wall. The HUD marker shows the point instead.
        MeshFilter filter = go.GetComponent<MeshFilter>();

        if (filter != null)
        {
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        }

        MeshRenderer marker = go.GetComponent<MeshRenderer>();

        if (marker != null)
        {
            marker.enabled = false;
        }

        zone.controllingTeam = side > 0 ? Team.AlliedPowers : Team.CentralPowers;
        zone.controlPercent = side > 0 ? 100f : -100f;
        zone.attackSector = 0;
        SetLetter(zone, letter);
        EditorUtility.SetDirty(go.transform);
        return zone;
    }

    // A few pack materials (the intact vehicles, decals, glass, water) still
    // use the built-in Standard shader, which draws pink under URP.
    private static void ConvertPackMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");

        if (lit == null)
        {
            report.AppendLine("URP Lit shader not found; materials left alone");
            return;
        }

        var converted = new List<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { PackFolder + "/Materials" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null || material.shader == null || material.shader.name != "Standard")
            {
                continue;
            }

            Texture albedo = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            Texture normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            Color color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            float smoothness = material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : 0f;
            float metallic = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f;
            float cutoff = material.HasProperty("_Cutoff") ? material.GetFloat("_Cutoff") : 0.5f;
            int mode = material.HasProperty("_Mode") ? Mathf.RoundToInt(material.GetFloat("_Mode")) : 0;

            material.shader = lit;
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);

            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }

            if (mode == 1)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", cutoff);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = 2450;
            }
            else if (mode >= 2)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }

            EditorUtility.SetDirty(material);
            converted.Add(material.name);
        }

        if (converted.Count > 0)
        {
            report.AppendLine("Materials moved to URP Lit: " + string.Join(", ", converted));
        }
    }

    // Sky, sun, ambient, fog and grading all live in LightingSetup.
    private static void SetAtmosphere()
    {
        LightingSetup.Apply(null);
    }

    // ---------------------------------------------------------------- helpers

    private static void Plan(string prefab, Vector2 at, float yaw, float scale, float sink, float align, string group, float tilt = 0f)
    {
        if (tilt != 0f)
        {
            tiltedPlans.Add((prefab, at, yaw, sink, tilt));
            return;
        }

        if (IsHouse(prefab))
        {
            at = HouseSpot(prefab, at, yaw);
            scale *= HouseScale;
        }

        planned.Add((prefab, at, yaw, scale, sink, align, group));
    }

    private static bool IsHouse(string prefab) => prefab.StartsWith("Bld_House") || prefab.StartsWith("Bld_Destroyed_House");

    // Where the pivot goes for the middle to stay where it was planned.
    private static Vector2 HouseSpot(string prefab, Vector2 at, float yaw)
    {
        Vector2 offset = Footprint(prefab).offset * (HouseScale - 1f);
        Vector3 shift = Quaternion.Euler(0f, yaw, 0f) * new Vector3(offset.x, 0f, offset.y);
        return at - new Vector2(shift.x, shift.z);
    }

    // ---------------------------------------------------------------- canal

    // Climb-out ramps: x of the top end, which way along x it runs down, bank.
    private static readonly List<(float topX, float down, int side)> canalRamps = new List<(float, float, int)>();
    // The hand-built village and its bridges are replaced by PlanVillage and
    // PlaceBridges; they are kept, switched off, under "Old Village
    // (disabled)". Networked objects are left in place; anything else with
    // scripts on it goes too and is listed.
    private static void RetireOldVillage()
    {
        const string holderName = "Old Village (disabled)";
        var roots = new List<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
        GameObject holder = roots.Find(r => r.name == holderName);
        GameObject splitMarker = roots.Find(r => r.name == "MapBuilder: village split for the canal");
        Rect area = Rect.MinMaxRect(14f, -56f, 86f, 56f);
        var moved = new List<string>();
        var kept = new List<string>();
        var scripted = new List<string>();

        if (splitMarker != null)
        {
            Object.DestroyImmediate(splitMarker);
        }

        // Only the first time: anything put in the village area since is
        // the user's.
        if (holder != null)
        {
            report.AppendLine("Old village: already retired; objects placed in the village since are left alone");
            return;
        }

        foreach (GameObject root in roots)
        {
            if (root == null || root == holder || !root.activeInHierarchy || root.name == RootName
                || root.GetComponentInChildren<Terrain>() != null || root.GetComponentInChildren<ObjectiveCaptureZone>() != null)
            {
                continue;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
            {
                continue;
            }

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

            if (!root.name.StartsWith("Bld_Bridge_0") && !area.Contains(new Vector2(bounds.center.x, bounds.center.z)))
            {
                continue;
            }

            bool networked = false, hasScripts = false;

            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                hasScripts = true;
                networked |= (behaviour.GetType().Namespace ?? "").StartsWith("FishNet");
            }

            if (networked)
            {
                kept.Add(root.name);
                continue;
            }

            if (hasScripts)
            {
                scripted.Add(root.name);
            }

            if (holder == null)
            {
                holder = new GameObject(holderName);
            }

            root.transform.SetParent(holder.transform, true);
            moved.Add(root.name);
        }

        if (holder != null)
        {
            holder.SetActive(false);
        }

        report.AppendLine("Old village: " + (moved.Count > 0 ? moved.Count + " hand-placed objects moved into the disabled \"" + holderName + "\"" : "already retired")
            + (scripted.Count > 0 ? " (with scripts on them: " + string.Join(", ", scripted) + ")" : "")
            + (kept.Count > 0 ? "; left in place (networked): " + string.Join(", ", kept) : ""));
    }

    // The viaduct's ground stays flat and clear of craters and clutter.
    private static void PlanViaduct()
    {
        float reach = ViaductEndZ + ViaductRampLength;
        calmZones.Add(new Zone { isRect = true, rect = Rect.MinMaxRect(ViaductX - 4.5f, -reach, ViaductX + 4.5f, reach), falloff = 6f });

        for (float z = -reach; z <= reach; z += 3f)
        {
            occupied.Add(new Vector3(ViaductX, z, ViaductHalfWidth + 1.5f));
        }
    }

    // The viaduct, and the two stone bridges across the canal, their decks
    // flush with the embankments CanalAndViaduct builds up to them.
    private static void PlaceBridges(Transform root)
    {
        Transform group = new GameObject("Bridges").transform;
        group.SetParent(root, false);
        int segments = 0;

        for (int k = -ViaductHalfCount; k <= ViaductHalfCount; k++)
        {
            Vector2 at = new Vector2(ViaductX, k * ViaductSpacing);
            GameObject segment = Instantiate("Bld_Bridge_01", group, at, 90f, 1f, GroundAt(at.x, at.y) - ViaductBaseY, 0f, 0f);

            if (segment != null)
            {
                segment.transform.localScale = new Vector3(1f, ViaductTall, 1f);
                segments++;
            }
        }

        foreach (float x in new[] { MainBridgeX, WestBridgeX })
        {
            Instantiate("Bld_Bridge_02", group, new Vector2(x, CanalZ), 90f, 1f, GroundAt(x, CanalZ) - (BridgeDeckY - StoneBridgeDeck), 0f, 0f);
        }

        report.AppendLine("Viaduct: " + segments + " arches, z " + (-ViaductEndZ) + " to " + ViaductEndZ + ", earth ramps to " + (ViaductEndZ + ViaductRampLength)
            + "; stone bridges at x " + MainBridgeX + " and " + WestBridgeX + ", deck " + (BridgeDeckY - GroundY).ToString("0.00") + " m above the ground");
    }

    // Terrain: the canal cut, the viaduct's end ramps and the stone bridges'
    // embankments.
    private static float CanalAndViaduct(float x, float z, float h)
    {
        float acrossViaduct = Smooth(ViaductHalfWidth + 6f, ViaductHalfWidth + 0.3f, Mathf.Abs(x - ViaductX));
        float pastEnd = Mathf.Abs(z) - ViaductEndZ;

        if (acrossViaduct > 0f && pastEnd > -1f && pastEnd < ViaductRampLength)
        {
            float top = Mathf.Lerp(ViaductDeckY, h, Ramp(pastEnd / ViaductRampLength));
            h = Mathf.Max(h, Mathf.Lerp(h, top, acrossViaduct));
        }

        // Stone bridges: ground built up under the ends of the deck (just
        // below it, out of sight) and ramped down to the street.
        foreach (float bridgeX in new[] { MainBridgeX, WestBridgeX })
        {
            float across = Smooth(StoneBridgeHalfWidth + 2.8f, StoneBridgeHalfWidth + 0.4f, Mathf.Abs(x - bridgeX));
            float dz = Mathf.Abs(z - CanalZ);
            float deckEnd = StoneBridgeHalfLength + 0.5f;

            if (across <= 0f || dz > deckEnd + BridgeRampLength)
            {
                continue;
            }

            float top = dz <= deckEnd
                ? BridgeDeckY - 0.02f - 0.3f * Smooth(StoneBridgeHalfLength + 0.2f, StoneBridgeHalfLength - 0.4f, dz)
                : Mathf.Lerp(BridgeDeckY - 0.02f, h, Smooth(deckEnd, deckEnd + BridgeRampLength, dz));
            h = Mathf.Max(h, Mathf.Lerp(h, top, across));
        }

        float canal = CanalAcross(x, z);

        if (canal <= 0f)
        {
            return h;
        }

        float ends = Smooth(CanalWestX, CanalWestX + CanalRamp, x) * Smooth(CanalEastX, CanalEastX - CanalRamp, x);
        float bed = Mathf.Lerp(h, CanalBedY, ends);
        return Mathf.Min(h, Mathf.Lerp(h, bed, canal));
    }

    // 1 over the canal bed, 0 beyond the top of the bank. The bank is steep
    // (no climbing out) except at the notches.
    private static float CanalAcross(float x, float z)
    {
        if (x < CanalWestX - 1f || x > CanalEastX + 1f)
        {
            return 0f;
        }

        // The banks have slid and crumbled: they wander outwards by up to a
        // metre and a half, but not at the bridges, whose feet stand on them.
        float bridge = Mathf.Min(Mathf.Abs(x - ViaductX) - ViaductHalfWidth,
            Mathf.Min(Mathf.Abs(x - MainBridgeX), Mathf.Abs(x - WestBridgeX)) - StoneBridgeHalfWidth);
        float worn = Smooth(0.8f, 4f, bridge);
        float dz = Mathf.Abs(z - CanalZ);
        float ragged = Fbm(x + 7900f, z + 7700f, 0.3f, 2);
        float bank = dz - CanalHalfBed - worn * Mathf.Max(-0.1f, 0.5f + 1.1f * Fbm(x + 7700f, z * 0.3f + 7900f, 0.085f, 2) + 0.35f * ragged);
        float depth = CanalSide(bank);
        float rampEdge = CanalHalfBed + CanalBank + CanalRampWidth;

        foreach ((float topX, float down, int side) in canalRamps)
        {
            float u = (x - topX) * down / CanalRampLength;   // 0 at the top, 1 at the bottom

            if ((z - CanalZ) * side <= 0f || u < 0f || u > 1.6f)
            {
                continue;
            }

            // Its floor goes on a little at the bottom, and the bank comes
            // round the end of it in a curve.
            float down01 = Ramp(u);
            float past = Mathf.Max(0f, (u - 1f) * CanalRampLength + 0.6f), aside = Mathf.Max(0f, dz - rampEdge + 1.2f);
            float from = Mathf.Sqrt(past * past + aside * aside) - 1.2f - 0.3f * worn * ragged;
            depth = Mathf.Max(depth, Mathf.Max(down01 * CanalSide(from), down01 * down01 * CanalSide(SmoothMin(from, bank, 1.6f))));
        }

        return depth;
    }

    private static float CanalSide(float distance) => Bank(0f, CanalBank, distance);

    // Up to two ramps per bank, one each side of the main bridge, where nothing
    // stands: never under a bridge or the viaduct, and where the canal is at
    // full depth.
    private static void PlanCanalRamps()
    {
        (float min, float max, float bridgeSide)[] stretches =
        {
            (WestBridgeX + 5.5f, MainBridgeX - 5.5f, 1f),
            (MainBridgeX + 5.5f, ViaductX - 5f, -1f)
        };
        float bandZ = CanalHalfBed + CanalBank + CanalRampWidth * 0.5f;

        foreach (int side in new[] { 1, -1 })
        {
            foreach (var stretch in stretches)
            {
                // Top end nearest the main bridge: down from the bridgehead
                // into the canal. Slide away from the bridge until it is clear.
                float down = -stretch.bridgeSide;
                bool placed = false;

                for (float shift = 0f; stretch.max - stretch.min - shift >= CanalRampLength && !placed; shift += 0.5f)
                {
                    float topX = stretch.bridgeSide > 0f ? stretch.max - shift : stretch.min + shift;
                    bool clear = true;

                    for (float t = -1f; t <= CanalRampLength + 1f && clear; t += 1f)
                    {
                        clear = Clear(new Vector2(topX + down * t, CanalZ + side * bandZ), CanalRampWidth * 0.5f + 0.4f);
                    }

                    if (clear)
                    {
                        canalRamps.Add((topX, down, side));
                        placed = true;

                        for (float t = 0f; t <= CanalRampLength; t += 1.5f)
                        {
                            occupied.Add(new Vector3(topX + down * t, CanalZ + side * bandZ, CanalRampWidth * 0.5f + 0.6f));
                        }
                    }
                }

                if (!placed)
                {
                    // Cutting it anyway would leave whatever stands there
                    // floating; the canal ends and the other ramps still lead out.
                    report.AppendLine("No clear bank for a canal ramp on the " + (side > 0 ? "north" : "south") + " bank, x "
                        + stretch.min + "-" + stretch.max + "; left out");
                }
            }
        }

        var where = new List<string>();
        foreach (var r in canalRamps) where.Add((r.side > 0 ? "N " : "S ") + r.topX.ToString("0.#"));
        report.AppendLine("Canal ramps (top end): " + string.Join(", ", where));
    }

    // Muddy standing water (Shaders/Stream), dark where it is deep.
    private static Material CanalWaterMaterial()
    {
        string path = LayerFolder + "/CanalWater.mat";
        Material water = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (water == null)
        {
            // Set only when first made: after that it is yours to tune.
            water = new Material(Shader.Find("Wire and Warfare/Stream"));
            water.SetColor("_BaseColor", new Color(0.16f, 0.17f, 0.12f));
            AssetDatabase.CreateAsset(water, path);
        }
        else if (water.shader.name != "Wire and Warfare/Stream")
        {
            Color deep = water.GetColor("_BaseColor");      // as it was
            water.shader = Shader.Find("Wire and Warfare/Stream");
            water.renderQueue = -1;
            water.SetColor("_BaseColor", deep);
            EditorUtility.SetDirty(water);
        }

        return water;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(go.transform.position, Vector3.zero);
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static bool NearCanal(Vector2 p, float margin)
    {
        return p.x > CanalWestX - margin && p.x < CanalEastX + margin
            && Mathf.Abs(p.y - CanalZ) < CanalHalfBed + 2f * CanalBank + CanalRampWidth + margin;
    }

    // Standing water in the canal bed, a wreck on the main bridge, one in
    // the canal, and barricades at the bridgeheads.
    private static void PlanCanalDressing()
    {
        Vector2 main = new Vector2(MainBridgeX, CanalZ);
        Plan("Prop_Barricade_02", main + new Vector2(-1.4f, 12.5f), 85f, 1f, 0.05f, 0f, "Canal");
        Plan("Prop_Barricade_01", main + new Vector2(1.6f, -12.5f), 95f, 1f, 0.05f, 0f, "Canal");
        Plan("Prop_Barricade_03", new Vector2(WestBridgeX + 1.5f, 12.5f), 90f, 1f, 0.05f, 0f, "Canal");
        Plan("Prop_Barricade_03", new Vector2(WestBridgeX - 1.5f, -12.5f), 90f, 1f, 0.05f, 0f, "Canal");
        Plan("Veh_Whippet_Destroyed_01", new Vector2(33.5f, CanalZ + 0.6f), 82f, 1f, 0.1f, 0f, "Canal");
    }

    private const float CanalWaterY = CanalBedY + 0.18f;
    private const float CanalWaterHalf = CanalHalfBed + 2f * CanalBank + CanalRampWidth + 4f;

    private static void PlaceCanalWater(Transform root)
    {
        Material water = CanalWaterMaterial();
        // Much further than it is wet: the ground cuts it off, not a straight edge,
        // and who digs into the bank finds the water there too.
        float west = CanalWestX - 4f;
        float east = CanalEastX + 4f;
        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "Canal Water";
        plane.transform.SetParent(root, false);
        plane.transform.position = new Vector3((west + east) * 0.5f, CanalWaterY, CanalZ);
        plane.transform.localScale = new Vector3((east - west) / 10f, 1f, CanalWaterHalf * 2f / 10f);
        Object.DestroyImmediate(plane.GetComponent<Collider>());

        if (water != null)
        {
            plane.GetComponent<MeshRenderer>().sharedMaterial = water;
        }

        report.AppendLine("Canal: x " + CanalWestX + " to " + CanalEastX + ", " + (GroundY - CanalBedY) + " m deep, bed "
            + (CanalHalfBed * 2f) + " m wide" + (water != null ? "" : " (no water material)"));

        // A wrecked armoured car on the main bridge, along the deck and off
        // to one side: cover on the bridge, a gap of about 2 m to get past.
        Vector2 at = new Vector2(MainBridgeX + 0.9f, CanalZ + 3f);
        Transform group = root.Find("Canal");

        if (group == null)
        {
            group = new GameObject("Canal").transform;
            group.SetParent(root, false);
        }

        plane.transform.SetParent(group, true);
        GameObject car = Instantiate("Veh_RollsRoyce_ArmoredCar_Destroyed_01", group, at, 8f, 1f,
            GroundAt(at.x, at.y) - BridgeDeckY, 0f, 0f);

        if (car != null)
        {
            Bounds b = RendererBounds(car);

            if (b.size.x > b.size.z)
            {
                car.transform.rotation = Quaternion.Euler(0f, 98f, 0f);
                b = RendererBounds(car);
            }

            report.AppendLine("Armoured car on the main bridge: " + b.size.x.ToString("0.0") + " x " + b.size.z.ToString("0.0") + " m");
        }
    }

    // Spawn spots on each bank by the main bridge: room for a standing
    // player, on the ground (not a roof), off the bridge and out of the canal.
    private static Transform[] MakeBridgeheadSpawns(Transform parent, int side)
    {
        Physics.SyncTransforms();
        var picked = new List<Transform>();

        for (float dz = 0f; dz <= 6f && picked.Count < 3; dz += 1f)
        {
            for (float dx = 0f; dx <= 7f && picked.Count < 3; dx += 1f)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    if (picked.Count >= 3) break;

                    Vector3 probe = new Vector3(MainBridgeX + sx * (2f + dx), 30f, side * (12f + dz));

                    if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)
                        || hit.collider.GetComponent<TerrainCollider>() == null || Vector3.Angle(hit.normal, Vector3.up) > 20f)
                    {
                        continue;
                    }

                    if (Physics.CheckCapsule(hit.point + Vector3.up * 0.6f, hit.point + Vector3.up * 1.7f, 0.55f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    bool tooClose = false;
                    foreach (Transform other in picked) tooClose |= Vector3.Distance(other.position, hit.point) < 2.5f;
                    if (tooClose) continue;

                    var spot = new GameObject((side > 0 ? "Allied" : "Central") + " B spawn " + (picked.Count + 1)).transform;
                    spot.SetParent(parent, false);
                    spot.position = hit.point + Vector3.up * 0.1f;
                    spot.rotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
                    picked.Add(spot);
                }
            }
        }

        return picked.ToArray();
    }

    // ---------------------------------------------------------------- village

    // The village round the canal crossing, the same on both banks
    // (mirrored). Along the canal a towpath: sandbags facing across the
    // water, cargo and a wrecked tank for cover. Behind it a street along
    // each quay and the main street up from the bridge, lined with rows of
    // houses (mostly ruins), yards and fences at the back, one pillbox.
    private const float QuayStreetZ = 22f;
    private const float BackStreetZ = 44f;
    private const float TowpathWallZ = 11.5f;

    // Row buildings are house sized; the preset ruins (12-14 m compounds)
    // stand on their own.
    private static readonly string[] VillageRuins =
    {
        "Bld_Destroyed_House_Wood_04", "Bld_Destroyed_House_Wood_05", "Bld_House_Destroyed_01"
    };

    private static readonly string[] VillageLandmarks =
    {
        "Bld_House_Destroyed_Preset_02", "Bld_House_Destroyed_Preset_03", "Bld_House_Destroyed_Preset_01"
    };

    private static readonly string[] TallTrees =
    {
        "Env_Tree_Dead_02", "Env_Tree_Dead_03", "Env_Tree_Dead_04", "Env_Tree_Dead_05", "Env_Tree_Dead_06",
        "Env_Tree_Dead_07", "Env_Tree_Dead_08", "Env_Tree_Dead_09", "Env_Tree_Dead_10"
    };

    private static readonly string[] Fences = { "Prop_Fence_01_01", "Prop_Fence_01_02", "Prop_Fence_01_03", "Prop_Fence_01_04" };

    private static void PlanVillage()
    {
        // Built a little back from the viaduct so its arches stay open.
        Rect west = Rect.MinMaxRect(Village.xMin + 2f, -Village.yMax, ViaductX - ViaductHalfWidth - 1.5f, Village.yMax);
        int buildings = 0, details = 0;
        System.Random mapRng = rng;

        foreach (int side in new[] { 1, -1 })
        {
            // Both banks from the same dice, so each team gets the same cover.
            rng = new System.Random(7351);
            Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;
            Vector2 away = new Vector2(0f, side);
            int intact = 6;
            float quayFace = (QuayStreetZ + 2.5f) * side;
            float backFace = (BackStreetZ - 2.5f) * side;

            // Two blocks either side of the main street, between the quay
            // street and the back street: one row facing each, back to back
            // with yards between.
            // West of the main street: a row facing the quay street and one
            // facing the back street, yards between. East of it: a row facing
            // the main street, and a big ruined house beyond the back street.
            buildings += PlanRow(new Vector2(19f, quayFace), Vector2.right, MainBridgeX - 3f - 19f, away, west, ref intact);
            buildings += PlanRow(new Vector2(19f, backFace), Vector2.right, MainBridgeX - 3f - 19f, -away, west, ref intact);
            buildings += PlanRow(new Vector2(MainBridgeX + 3f, quayFace), away, Mathf.Abs(backFace - quayFace), Vector2.right, west, ref intact);

            Rect beyond = Rect.MinMaxRect(MainBridgeX + 2.5f, side > 0 ? BackStreetZ + 2f : -58f, ViaductX - ViaductHalfWidth - 1.5f,
                side > 0 ? 58f : -BackStreetZ - 2f);

            foreach (string landmark in VillageLandmarks)
            {
                Vector2 size = Footprint(landmark).size;
                Vector2 center = new Vector2(beyond.center.x, (BackStreetZ + 2.5f + size.y * 0.5f) * side);

                if (BoxFits(center, Vector2.right, size.x, away, size.y, beyond))
                {
                    PlanBuilding(landmark, center, side > 0 ? 0f : 180f, "Village", 0.1f);
                    buildings++;
                    break;
                }
            }

            // The towpath: sandbags facing across the canal, either side
            // of the bridge, built for the team on that bank every round.
            foreach (float x in new[] { 31.6f, 34.7f, 52.4f, 55.5f })
            {
                Vector2 at = new Vector2(x, TowpathWallZ * side);
                wirePlans.Add((FortificationType.Sandbags, team, at, side > 0 ? 0f : 180f));
                occupied.Add(new Vector3(at.x, at.y, 1.7f));
                details++;
            }

            // A wrecked tank on the towpath east of the bridge, cargo west of it.
            PlanBuilding(side > 0 ? "Veh_Mark_5_Male_Destroyed_01" : "Veh_A7V_Destroyed_01", new Vector2(57.5f, 16f * side),
                side > 0 ? 95f : 265f, "Village", 0.15f);
            (string prefab, float x, float z, float yaw)[] towpath =
            {
                ("Prop_Crate_Pile_01", 33f, 15.8f, 10f), ("Prop_Barrel_Stak_02", 37.6f, 15.2f, 0f),
                ("Prop_Crate_03_01", 35.4f, 16.6f, 35f), ("Prop_Slatbox_01", 51.8f, 16.2f, -20f),
                ("Prop_Barrel_01", 52.6f, 17.4f, 0f), ("Prop_Sandbag_Singles_01", 30.2f, 14.6f, 60f)
            };

            foreach (var item in towpath)
            {
                Vector2 at = new Vector2(item.x, item.z * side);
                Plan(item.prefab, at, item.yaw + (side > 0 ? 0f : 180f), 1f, 0.03f, 0.2f, "Village");
                occupied.Add(new Vector3(at.x, at.y, 1.2f));
                details++;
            }

            // Telegraph poles along the canal side of the quay street.
            foreach (float x in new[] { 21f, 35.5f, 60f })
            {
                Plan("Prop_Powerpole_01_01", new Vector2(x, (QuayStreetZ - 2.6f) * side), 0f, 1f, 0.2f, 0f, "Village");
                details++;
            }

            // Barricades at the street ends.
            Plan("Prop_Barricade_01", new Vector2(18.2f, QuayStreetZ * side), 90f, 1f, 0.05f, 0f, "Village");
            Plan("Prop_Barricade_02", new Vector2(61.2f, QuayStreetZ * side), 90f, 1f, 0.05f, 0f, "Village");
            Plan("Prop_Barricade_03", new Vector2(MainBridgeX - 1.2f, 49f * side), 0f, 1f, 0.05f, 0f, "Village");
            details += 3;

            // The pillbox at the back, door to its own rear, covering the street.
            foreach (float x in new[] { 30f, 24f, 36f })
            {
                Vector2 door = new Vector2(x, 51.5f * side);

                if (Clear(door - new Vector2(0f, 1.35f * BunkerScale * side), 3.4f * BunkerScale))
                {
                    PlanBunker(door, side, "Village");
                    details++;
                    break;
                }
            }

            // Yards behind the rows: fences with gaps, wood piles.
            foreach ((float from, float to) in new[] { (19f, MainBridgeX - 3f) })
            {
                for (float x = from; x + 2.4f < to; x += 2.45f)
                {
                    Vector2 p = new Vector2(x + 1.2f, 48f * side);

                    if (Rand(0f, 1f) < 0.25f || !Clear(p, 1f) || LaneDistance(p) < 2.5f)
                    {
                        continue;
                    }

                    Plan(Pick(Fences), new Vector2(x, 48f * side), Rand(-3f, 3f), 1f, 0.05f, 0f, "Village");
                    details++;
                }
            }

            for (int i = 0, tries = 0; i < 4 && tries < 60; tries++)
            {
                Vector2 p = new Vector2(Rand(20f, 60f), Rand(31.5f, 35f) * side);

                if (!Clear(p, 1.4f) || LaneDistance(p) < 2.5f)
                {
                    continue;
                }

                Plan(Pick("Prop_Wood_Pile_01", "Prop_LogPile_02", "Prop_Wood_Tent_01", "Prop_Bench_01", "Prop_Barrel_Half_01"),
                    p, Rand(0f, 360f), 1f, 0.03f, 0.2f, "Village");
                occupied.Add(new Vector3(p.x, p.y, 1.2f));
                details++;
                i++;
            }
        }

        rng = mapRng;
        report.AppendLine("Village: " + buildings + " buildings in rows, " + details + " other pieces (towpath sandbags, cover, yards)");
        var fails = new List<string>();
        foreach (var pair in rowFails) fails.Add(pair.Key + " x" + pair.Value);
        report.AppendLine("  row misses: " + string.Join("; ", fails));
        rowFails.Clear();
    }

    // Buildings side by side along a street. The row starts at start and runs
    // length metres along dir; each building's street face is on that line
    // and its body goes outward. Alleys and yards between them.
    private static int PlanRow(Vector2 start, Vector2 dir, float length, Vector2 outward, Rect bounds, ref int intactLeft)
    {
        float yaw = Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg;
        float cursor = Rand(0f, 1f);
        int placed = 0;

        for (int attempt = 0; attempt < 40 && cursor < length - 3f; attempt++)
        {
            bool intact = intactLeft > 0 && Rand(0f, 1f) < 0.65f;
            string prefab = intact ? Pick("Bld_House_01", "Bld_House_02") : Pick(VillageRuins);
            Vector2 size = Footprint(prefab).size;
            Vector2 center = start + dir * (cursor + size.x * 0.5f) + outward * (size.y * 0.5f);

            if (cursor + size.x > length || !BoxFits(center, dir, size.x, outward, size.y, bounds))
            {
                string why = cursor + size.x > length ? "length" : boxFail;
                rowFails[why] = (rowFails.TryGetValue(why, out int n) ? n : 0) + 1;
                cursor += 1f;
                continue;
            }

            PlanBuilding(prefab, center, yaw, "Village", 0.1f);

            if (intact)
            {
                intactLeft--;
            }

            placed++;
            cursor += size.x + Rand(1.8f, 3.5f);
        }

        return placed;
    }

    // A building or wreck by the middle of its footprint (pivots are often
    // off to one side), keeping the ground it covers clear.
    private static void PlanBuilding(string prefab, Vector2 center, float yaw, string group, float sink)
    {
        (Vector2 size, Vector2 offset) = Footprint(prefab);
        Vector3 shift = Quaternion.Euler(0f, yaw, 0f) * new Vector3(offset.x, 0f, offset.y);
        Plan(prefab, center - new Vector2(shift.x, shift.z), yaw, 1f, sink, 0f, group);
        Vector3 across = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 deep = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        OccupyBox(center, new Vector2(across.x, across.z), size.x, new Vector2(deep.x, deep.z), size.y);
    }

    private static readonly Dictionary<string, int> rowFails = new Dictionary<string, int>();
    private static string boxFail;

    private static bool BoxFits(Vector2 center, Vector2 dir, float width, Vector2 outward, float depth, Rect bounds)
    {
        boxFail = "bounds";

        foreach (float a in new[] { -0.5f, 0.5f })
        {
            foreach (float b in new[] { -0.5f, 0.5f })
            {
                if (!bounds.Contains(center + dir * (width * a) + outward * (depth * b))) return false;
            }
        }

        float r = Mathf.Min(width, depth) * 0.5f;
        float half = Mathf.Max(width, depth) * 0.5f - r;
        Vector2 axis = width >= depth ? dir : outward;

        for (float t = -half; t <= half + 0.01f; t += Mathf.Max(r, 0.5f))
        {
            Vector2 p = center + axis * t;
            boxFail = !Clear(p, r) ? "clear at " + p.ToString("0") : LaneDistance(p) < r + 1.8f ? "lane" : NearCanal(p, r + 1f) ? "canal" : null;
            if (boxFail != null) return false;
        }

        return true;
    }

    private static void OccupyBox(Vector2 center, Vector2 dir, float width, Vector2 outward, float depth)
    {
        float r = Mathf.Min(width, depth) * 0.5f;
        float half = Mathf.Max(width, depth) * 0.5f - r;
        Vector2 axis = width >= depth ? dir : outward;

        for (float t = -half; t <= half + 0.01f; t += Mathf.Max(r, 0.5f))
        {
            Vector2 p = center + axis * t;
            occupied.Add(new Vector3(p.x, p.y, r + 0.4f));
        }
    }

    private static readonly Dictionary<string, (Vector2 size, Vector2 offset)> footprints =
        new Dictionary<string, (Vector2, Vector2)>();

    // Width (local x) and depth (local z) of a prefab's most detailed
    // meshes, and where their middle is from the pivot, at yaw 0.
    private static (Vector2 size, Vector2 offset) Footprint(string prefabName)
    {
        if (footprints.TryGetValue(prefabName, out var known))
        {
            return known;
        }

        GameObject prefab = LoadPrefab(prefabName);
        var result = (size: new Vector2(4f, 4f), offset: Vector2.zero);

        if (prefab != null)
        {
            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            probe.transform.localScale = Vector3.one;
            var lowDetail = new HashSet<Renderer>();

            foreach (LODGroup group in probe.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = group.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (Renderer r in lods[i].renderers) if (r != null) lowDetail.Add(r);
            }

            Bounds b = default;
            bool any = false;

            foreach (Renderer r in probe.GetComponentsInChildren<Renderer>())
            {
                if (lowDetail.Contains(r)) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }

            Object.DestroyImmediate(probe);

            if (any)
            {
                result = (new Vector2(b.size.x, b.size.z), new Vector2(b.center.x, b.center.z));
            }
        }

        footprints[prefabName] = result;
        return result;
    }

    // ---------------------------------------------------------------- east flank

    // Between the viaduct and the farm road, mirrored: an overrun battery
    // (three guns in pits and their dump), a broken hedgerow across the
    // flank, a shattered orchard, tank wrecks nearer the middle; a ruined
    // farmstead on the centre line past the end of the canal.
    private static void PlanEastFlank()
    {
        int count = 0;

        foreach (int side in new[] { 1, -1 })
        {
            bool allied = side > 0;
            float facing = allied ? 180f : 0f;
            string[] guns = allied
                ? new[] { "Veh_QF-18_Destroyed _01", "Veh_BL_92_Destroyed_01", "Veh_QF-18_Destroyed _01" }
                : new[] { "Veh_FK_96_Destroyed _01", "Veh_21_CM_Destroyed _01", "Veh_FK_96_Destroyed _01" };
            float[] gunX = { 78f, 87f, 96f };

            for (int i = 0; i < 3; i++)
            {
                Vector2 gun = new Vector2(gunX[i], (40f + Rand(-1.5f, 1.5f)) * side);
                craters.Add(new Crater { center = gun, radius = 3.6f, depth = 0.55f });
                Plan(guns[i], gun, facing + Rand(-12f, 12f), 1f, 0.05f, 0.5f, "East Flank");
                Plan(Pick("Prop_Sandbag_Wall_01", "Prop_Sandbag_Wall_02"), gun + new Vector2(0f, -4.4f * side), 0f, 1f, 0.1f, 0.3f, "East Flank");
                Plan(Pick("Prop_Sandbag_Wall_01", "Prop_Sandbag_Wall_02"), gun + new Vector2(-3.7f, -2.2f * side), 90f, 1f, 0.1f, 0.3f, "East Flank");
                Plan(Pick("Prop_Sandbag_Wall_01", "Prop_Sandbag_Wall_02"), gun + new Vector2(3.7f, -2.2f * side), 90f, 1f, 0.1f, 0.3f, "East Flank");
                Plan(Pick("Prop_Shell_Stak_01", "Prop_Shell_Stak_02"), gun + new Vector2(2.4f, 3.4f * side), Rand(0f, 360f), 1f, 0f, 0f, "East Flank");
                Reserve(gun, 5f, 3f);
                count += 5;
            }

            Vector2 dump = new Vector2(87f, 49f * side);
            (string prefab, float dx, float dz, float yaw)[] stores =
            {
                ("Prop_Crate_Pile_01", -3f, 0f, 10f), ("Prop_Crate_Pile_02", 0.5f, 0.8f, -20f),
                ("Prop_Shell_Sleeve_Stak_03", 3.5f, -0.5f, 0f), ("Prop_Shell_Stak_02", -1f, -2.6f, 30f),
                ("Prop_Iron_Sheet_02", 5.5f, 1.5f, 60f), ("Prop_Wood_Tent_02", -6.5f, 0.5f, 90f)
            };

            foreach (var s in stores)
            {
                Plan(s.prefab, dump + new Vector2(s.dx, s.dz * side), s.yaw + facing, 1f, 0.03f, 0.3f, "East Flank");
                count++;
            }

            Reserve(dump, 8f, 3f);

            // A broken hedgerow right across the flank: fence, log piles,
            // gaps, a tree every so often.
            for (float x = ViaductX + 6f; x < 109f; x += 2.45f)
            {
                Vector2 p = new Vector2(x, (26f + 1.2f * Fbm(x, side * 10f, 0.08f, 1)) * side);
                float roll = Rand(0f, 1f);

                if (roll < 0.2f || RoadDistance(p) < 5f || !Clear(p, 1f))
                {
                    continue;
                }

                string prefab = roll < 0.75f ? Pick(Fences)
                    : roll < 0.9f ? Pick("Prop_LogPile_01", "Prop_LogPile_02", "Prop_LogPile_03")
                    : Pick("Prop_Wood_Pile_01", "Env_Mound_Dirt_01");
                Plan(prefab, p, roll < 0.75f ? Rand(-5f, 5f) : Rand(0f, 360f), 1f, 0.05f, 0.3f, "East Flank");
                occupied.Add(new Vector3(p.x, p.y, 1.3f));
                count++;
            }

            for (float x = ViaductX + 9f; x < 108f; x += Rand(7f, 11f))
            {
                Vector2 p = new Vector2(x, 28f * side);

                if (Clear(p, 1f) && RoadDistance(p) > 5f)
                {
                    Plan(Pick(TallTrees), p, Rand(0f, 360f), Rand(1.4f, 2.2f), 0.1f, 0.4f, "East Flank");
                    occupied.Add(new Vector3(p.x, p.y, 1.5f));
                    count++;
                }
            }

            // A shattered orchard behind the hedgerow.
            for (float ox = 97f; ox <= 109f; ox += 4f)
            {
                for (float oz = 31f; oz <= 37.5f; oz += 3.2f)
                {
                    Vector2 p = new Vector2(ox + Rand(-0.6f, 0.6f), oz * side + Rand(-0.6f, 0.6f));

                    if (Rand(0f, 1f) < 0.3f || !Clear(p, 1f) || RoadDistance(p) < 4f)
                    {
                        continue;
                    }

                    Plan(Rand(0f, 1f) < 0.75f ? "Env_Tree_Dead_01" : Pick("Env_Tree_Shards_01", "Env_Tree_Shards_02"), p,
                        Rand(0f, 360f), Rand(1.1f, 1.6f), 0.1f, 0.3f, "East Flank");
                    occupied.Add(new Vector3(p.x, p.y, 1f));
                    count++;
                }
            }

            // Tanks that got this far.
            (string prefab, Vector2 at, float yaw)[] wrecks = allied
                ? new[] { ("Veh_Mark_5_Male_Destroyed_01", new Vector2(80f, 15f), 160f), ("Veh_Saint_Chamon_Destroyed_01", new Vector2(95f, 19f), 70f) }
                : new[] { ("Veh_A7V_Destroyed_01", new Vector2(81f, -14f), 20f), ("Veh_Saint_Chamon_Destroyed_02", new Vector2(94f, -20f), 250f) };

            foreach (var w in wrecks)
            {
                Plan(w.prefab, w.at, w.yaw, 1f, 0.25f, 0.6f, "Wrecks");
                Reserve(w.at, 5.5f, 5f);
                count++;
            }
        }

        // The farmstead past the end of the canal.
        PlanBuilding("Bld_House_Destroyed_Preset_01", new Vector2(101f, 2.5f), 90f, "East Flank", 0.15f);
        PlanBuilding("Bld_Destroyed_House_Wood_04", new Vector2(101f, -10f), 0f, "East Flank", 0.1f);
        calmZones.Add(new Zone { center = new Vector2(103f, 0f), radius = 9f, falloff = 6f });

        for (float fz = -7f; fz < 9f; fz += 2.45f)
        {
            if (Rand(0f, 1f) < 0.3f) continue;
            Plan(Pick(Fences), new Vector2(92.5f, fz), 90f + Rand(-4f, 4f), 1f, 0.05f, 0f, "East Flank");
            count++;
        }

        Plan("Prop_Wood_Pile_02", new Vector2(95f, -6f), 20f, 1f, 0.03f, 0.3f, "East Flank");
        Plan("Prop_Barrel_Half_01", new Vector2(96f, 7.5f), 0f, 1f, 0.03f, 0.3f, "East Flank");
        report.AppendLine("East flank: " + (count + 4) + " pieces (batteries, hedgerows, orchards, wrecks, farmstead)");
    }

    // ---------------------------------------------------------------- map edge

    // Signed distance to the edge of the play area (negative inside) round a
    // rounded outline that wanders, so the edge reads as country, not a box.
    // ---------------------------------------------------------------- bounds

    private const float BoundsEdgeDistance = 18f;   // the battlefield ends this far past the edge (EdgeDistance)
    private const int BoundsCorners = 256;

    // The out-of-bounds line (MapBounds): where the ground round the map
    // has risen part way up the bank, found along rays from the middle.
    // No wall; players are warned and, if they stay out, killed.
    private static MapBounds PlaceMapBounds(Transform root)
    {
        var holder = new GameObject("Map Bounds");
        holder.transform.SetParent(root, false);
        MapBounds bounds = holder.AddComponent<MapBounds>();
        Vector2 centre = PlayArea.center;
        var outline = new Vector2[BoundsCorners];

        for (int i = 0; i < BoundsCorners; i++)
        {
            float angle = i * Mathf.PI * 2f / BoundsCorners;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float far = 0f;

            while (far < 600f && EdgeDistance(centre + direction * far) < BoundsEdgeDistance)
            {
                far += 1f;
            }

            float near = Mathf.Max(0f, far - 1f);

            for (int step = 0; step < 12; step++)
            {
                float mid = (near + far) * 0.5f;

                if (EdgeDistance(centre + direction * mid) < BoundsEdgeDistance)
                {
                    near = mid;
                }
                else
                {
                    far = mid;
                }
            }

            outline[i] = centre + direction * far;
        }

        bounds.outline = outline;
        return bounds;
    }

    // Every spawn point and objective must be well inside the line.
    private static void CheckBounds(MapBounds bounds)
    {
        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;

        foreach (Vector2 corner in bounds.outline)
        {
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner);
        }

        var points = new List<(string name, Vector3 position)>();

        foreach (TeamSpawnArea area in Object.FindObjectsByType<TeamSpawnArea>())
        {
            points.Add((area.name, area.transform.position));

            foreach (Transform child in area.transform)
            {
                points.Add((area.name + "/" + child.name, child.position));
            }
        }

        foreach (ObjectiveCaptureZone zone in Object.FindObjectsByType<ObjectiveCaptureZone>())
        {
            points.Add((zone.name, zone.transform.position));

            foreach (Transform[] spawns in new[] { zone.alliedSpawnPoints, zone.centralSpawnPoints })
            {
                foreach (Transform spawn in spawns ?? new Transform[0])
                {
                    if (spawn != null) points.Add((zone.name + "/" + spawn.name, spawn.position));
                }
            }
        }

        var outside = new List<string>();

        foreach ((string name, Vector3 position) in points)
        {
            if (!bounds.Inside(position))
            {
                outside.Add(name + " " + position.ToString("0"));
            }
        }

        report.AppendLine("Map bounds: " + bounds.outline.Length + " corners " + BoundsEdgeDistance + " m past the edge, x "
            + min.x.ToString("0") + " to " + max.x.ToString("0") + ", z " + min.y.ToString("0") + " to " + max.y.ToString("0")
            + ", " + bounds.secondsAllowed + " s to get back; " + (points.Count - outside.Count) + "/" + points.Count + " spawns and objectives inside"
            + (outside.Count > 0 ? ". OUTSIDE: " + string.Join("; ", outside) : ""));
    }

    private static float EdgeDistance(Vector2 p)
    {
        const float corner = 45f;
        Vector2 half = PlayArea.size * 0.5f - Vector2.one * corner;
        Vector2 q = new Vector2(Mathf.Abs(p.x - PlayArea.center.x), Mathf.Abs(p.y - PlayArea.center.y)) - half;
        float box = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - corner;
        return box + 9f * Fbm(p.x + 1300f, p.y - 700f, 0.011f, 2);
    }

    // A random point whose edge distance is between from and to.
    private static Vector2 EdgePoint(float from, float to)
    {
        Vector2 p = Vector2.zero;

        for (int i = 0; i < 300; i++)
        {
            p = new Vector2(Rand(PlayArea.xMin - 70f, PlayArea.xMax + 70f), Rand(PlayArea.yMin - 70f, PlayArea.yMax + 70f));
            float d = EdgeDistance(p);

            if (d >= from && d <= to)
            {
                return p;
            }
        }

        return p;
    }

    // Rock outcrops along the edge: a big boulder or two with smaller ones
    // round it, sunk and tipped, plus loose stones.
    private static int PlaceEdgeRocks(Transform parent)
    {
        int placed = 0;

        // Few, and out past the line: the country beyond must stay in view.
        for (int cluster = 0; cluster < 22; cluster++)
        {
            Vector2 center = EdgePoint(8f, 40f);

            if (RoadDistance(center) < 9f || NearTrench(center, 6f))
            {
                continue;
            }

            // Keep clear of anything already there (camps, the road, other
            // outcrops); the rocks of one outcrop may touch each other.
            if (!Clear(center, 9f))
            {
                continue;
            }

            int rocks = 2 + rng.Next(4);

            for (int i = 0; i < rocks; i++)
            {
                Vector2 p = i == 0 ? center : center + new Vector2(Rand(-7f, 7f), Rand(-7f, 7f));
                float scale = i == 0 ? Rand(2.4f, 4.2f) : Rand(0.9f, 2.4f);
                string prefab = Rand(0f, 1f) < 0.55f ? "Env_Rock_02" : "Env_Rock_01";

                if (RoadDistance(p) < 6f)
                {
                    continue;
                }

                if (Instantiate(prefab, parent, p, Rand(0f, 360f), scale, scale * Rand(0.25f, 0.55f), 0.6f, Rand(-14f, 14f)) != null)
                {
                    placed++;
                }
            }

            occupied.Add(new Vector3(center.x, center.y, 9f));

            for (int i = 0; i < 3; i++)
            {
                Vector2 p = center + new Vector2(Rand(-10f, 10f), Rand(-10f, 10f));
                if (RoadDistance(p) < 5f) continue;
                if (Instantiate(Pick("Env_Small_Rocks_01", "Env_Small_Rocks_02", "Env_Small_Rocks_03"), parent, p, Rand(0f, 360f),
                        Rand(1.5f, 3f), 0.02f, 0.9f, 0f) != null) placed++;
            }
        }

        return placed;
    }

    private const float TrenchWallLength = 3.0f;   // the TrenchWall model is 3.05 m long

    // Trench walls end to end along the enemy-facing edge of a trench floor,
    // on the stretches that run east-west (onlyAtZ: just the ones at that z,
    // the fire bays). skip(centre) leaves gaps.
    private static void PlanTrenchWalls(Trench trench, int side, float onlyAtZ, System.Func<Vector2, bool> skip)
    {
        Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;

        foreach ((Vector2 at, float yaw) in TrenchWallSlots(trench, side, onlyAtZ))
        {
            if (!skip(at))
            {
                wirePlans.Add((FortificationType.OldTrenchWall, team, at, yaw));
            }
        }
    }

    // Where trench walls go along a trench: (centre, yaw), in order.
    private static IEnumerable<(Vector2 at, float yaw)> TrenchWallSlots(Trench trench, int side, float onlyAtZ)
    {
        for (int i = 0; i + 1 < trench.points.Count; i++)
        {
            Vector2 a = trench.points[i];
            Vector2 b = trench.points[i + 1];
            float length = Vector2.Distance(a, b);

            if (length < TrenchWallLength
                || (!float.IsNaN(onlyAtZ) && (Mathf.Abs(a.y - onlyAtZ) > 0.01f || Mathf.Abs(b.y - onlyAtZ) > 0.01f)))
            {
                continue;
            }

            Vector2 along = (b - a) / length;

            if (Mathf.Abs(along.x) < 0.9f)
            {
                continue;
            }

            Vector2 towardEnemy = new Vector2(-along.y, along.x);
            if (towardEnemy.y * side > 0f) towardEnemy = -towardEnemy;

            // Local x along the trench, local +z facing into the trench.
            float yaw = -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
            Vector2 localZ = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
            if (Vector2.Dot(localZ, towardEnemy) > 0f) yaw += 180f;

            int count = Mathf.FloorToInt(length / TrenchWallLength);
            float first = (length - count * TrenchWallLength) * 0.5f + TrenchWallLength * 0.5f;

            for (int w = 0; w < count; w++)
            {
                Vector2 centreLine = a + along * (first + w * TrenchWallLength);
                yield return (centreLine + towardEnemy * (trench.halfFloor + TimberHalfThick), Mathf.Repeat(yaw, 360f));
            }
        }
    }

    // A bunker with its door (the pivot) facing the team's own rear and its
    // body towards the enemy, sunk so the door sill is at ground level.
    private static void PlanBunker(Vector2 door, int side, string group)
    {
        Plan("Bld_Bunker_01", door, side > 0 ? 180f : 0f, BunkerScale, BunkerSillHeight * BunkerScale - 0.03f, 0f, group);     // on its floor (BunkerFloorCut)
        Reserve(door - new Vector2(0f, 1.35f * BunkerScale * side), 3.2f * BunkerScale, 4f);
        bunkerSpots.Add(door - new Vector2(0f, 1.35f * BunkerScale * side));
        bunkerDoors.Add((door, side, group));
    }

    private static void Reserve(Vector2 at, float radius, float falloff)
    {
        occupied.Add(new Vector3(at.x, at.y, radius));
        calmZones.Add(new Zone { center = at, radius = radius, falloff = falloff });
    }

    private static bool IsFree(Vector2 p, float radius)
    {
        foreach (Zone zone in calmZones)
        {
            if (zone.DistanceOutside(p) < radius) return false;
        }

        foreach (Vector3 o in occupied)
        {
            if (Vector2.Distance(p, new Vector2(o.x, o.y)) < o.z + radius) return false;
        }

        return true;
    }

    private static bool Spaced(Vector2 p, float spacing)
    {
        foreach (Vector3 o in occupied)
        {
            if (Vector2.Distance(p, new Vector2(o.x, o.y)) < spacing) return false;
        }

        return true;
    }

    private static bool NearTrench(Vector2 p, float distance)
    {
        foreach (Trench now in trenches)
        {
            if (now.added) continue;
            Trench trench = now.former ?? now;
            if (!trench.bounds.Contains(p)) continue;
            trench.Nearest(p, out float d, out _);
            if (d < trench.halfTop + distance) return true;
        }

        return false;
    }

    private static bool InCrater(Vector2 p)
    {
        foreach (Crater c in craters)
        {
            if (Vector2.Distance(p, c.center) < c.radius * 1.1f) return true;
        }

        return false;
    }

    private static bool NearWire(Vector2 p, float distance)
    {
        float z = Mathf.Abs(p.y);
        return p.x > TrenchWestX - 2f && p.x < TrenchEastX + 2f && z > WireZ1 - 1.5f - distance && z < WireZ2 + 1.5f + distance;
    }

    private static float Calm(Vector2 p)
    {
        float calm = 1f;

        foreach (Zone zone in calmZones)
        {
            calm = Mathf.Min(calm, Smooth(0f, zone.falloff, zone.DistanceOutside(p)));
        }

        calm = Mathf.Min(calm, Mathf.Lerp(0.5f, 1f, Smooth(2f, 6f, LaneDistance(p))));
        return Mathf.Min(calm, Mathf.Lerp(0.3f, 1f, Smooth(3f, 9f, RoadDistance(p))));
    }

    private static float LaneDistance(Vector2 p)
    {
        float best = float.MaxValue;

        foreach (List<Vector2> lane in lanes)
        {
            for (int i = 0; i < lane.Count - 1; i++)
            {
                Vector2 a = lane[i];
                Vector2 ab = lane[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
        }

        return best;
    }

    private static float RoadDistance(Vector2 p)
    {
        float best = float.MaxValue;

        for (int i = 0; i < road.Count - 1; i++)
        {
            Vector2 a = road[i];
            Vector2 ab = road[i + 1] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }

        return best;
    }

    private static float RoadX(float z)
    {
        for (int i = 0; i < road.Count - 1; i++)
        {
            if (z >= road[i].y && z <= road[i + 1].y)
            {
                return Mathf.Lerp(road[i].x, road[i + 1].x, (z - road[i].y) / (road[i + 1].y - road[i].y));
            }
        }

        return road[0].x;
    }

    private static float DistanceOutside(Rect rect, Vector2 p)
    {
        if (rect.Contains(p))
        {
            return -Mathf.Min(Mathf.Min(p.x - rect.xMin, rect.xMax - p.x), Mathf.Min(p.y - rect.yMin, rect.yMax - p.y));
        }

        float dx = Mathf.Max(rect.xMin - p.x, 0f, p.x - rect.xMax);
        float dz = Mathf.Max(rect.yMin - p.y, 0f, p.y - rect.yMax);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float GroundAt(float x, float z)
    {
        return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
    }

    private static Vector3 GroundNormal(float x, float z)
    {
        Vector3 local = new Vector3(x, 0f, z) - terrain.transform.position;
        return terrain.terrainData.GetInterpolatedNormal(local.x / TerrainSize.x, local.z / TerrainSize.z);
    }

    private static float Fbm(float x, float z, float frequency, int octaves)
    {
        float sum = 0f, amplitude = 1f, norm = 0f;

        for (int o = 0; o < octaves; o++)
        {
            sum += amplitude * (Mathf.PerlinNoise(x * frequency + 1000f + 31.7f * o, z * frequency + 1000f + 17.3f * o) * 2f - 1f);
            norm += amplitude;
            amplitude *= 0.5f;
            frequency *= 2f;
        }

        return sum / norm;
    }

    // 0 at a, 1 at b (either direction), smooth in between.
    private static float Smooth(float a, float b, float v)
    {
        float t = Mathf.Clamp01((v - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    private static float Rand(float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    private static string Pick(params string[] options)
    {
        return options[rng.Next(options.Length)];
    }

    private static void IndexPrefabs()
    {
        prefabPaths = new Dictionary<string, string>();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PackFolder + "/Prefabs", TrenchKitSetup.Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            prefabPaths[Path.GetFileNameWithoutExtension(path)] = path;
        }
    }

    private static GameObject LoadPrefab(string name)
    {
        return prefabPaths.TryGetValue(name, out string path) ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
    }

    // ---------------------------------------------------------------- pictures

    private static void TakeShots(string prefix)
    {
        terrain = Object.FindAnyObjectByType<Terrain>();
        string folder = Path.GetFullPath("Builds/map-shots");
        Directory.CreateDirectory(folder);

        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        Shoot(folder, prefix + "-1-overhead", new Vector3(CenterX, 600f, 0f), Quaternion.Euler(90f, 0f, 0f), 280f);
        RenderSettings.fog = fog;
        Shoot(folder, prefix + "-2-oblique", new Vector3(CenterX, 120f, SpawnZ + 70f), Quaternion.Euler(22f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-3-allied-front-trench", Eye(25.5f, FrontZ), Quaternion.Euler(2f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-4-along-front-trench", Eye(-14f, -FrontZ), Quaternion.Euler(2f, 90f, 0f), 0f);
        Shoot(folder, prefix + "-5-spawn-trench", Eye(40f, SpawnZ), Quaternion.Euler(2f, 200f, 0f), 0f);
        Shoot(folder, prefix + "-6-road-and-wire", Eye(45f, FrontZ + 28f) + Vector3.up * 2f, Quaternion.Euler(8f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-7-small-village", Eye(26f, 3f), Quaternion.Euler(3f, 265f, 0f), 0f);
        Shoot(folder, prefix + "-8-wire-belt", Eye(20f, WireZ1 - 7f), Quaternion.Euler(4f, 20f, 0f), 0f);
        Shoot(folder, prefix + "-10-canal-above", new Vector3(42f, 46f, 52f), Quaternion.Euler(42f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-11-main-bridge", Eye(MainBridgeX + 1f, 24f), Quaternion.Euler(3f, 182f, 0f), 0f);
        Shoot(folder, prefix + "-13-canal-bed", new Vector3(27f, CanalBedY + 1.65f, -1f), Quaternion.Euler(2f, 90f, 0f), 0f);
        Shoot(folder, prefix + "-14-viaduct-over-canal", Eye(54f, -14f), Quaternion.Euler(2f, 35f, 0f), 0f);
        Shoot(folder, prefix + "-15-viaduct-ramp", new Vector3(59.5f, 7.5f, ViaductEndZ + ViaductRampLength + 4f), Quaternion.Euler(12f, 165f, 0f), 0f);
        Shoot(folder, prefix + "-16-quay-street", Eye(20f, QuayStreetZ), Quaternion.Euler(3f, 90f, 0f), 0f);
        Shoot(folder, prefix + "-17-towpath", Eye(30f, 13.5f), Quaternion.Euler(3f, 100f, 0f), 0f);
        Shoot(folder, prefix + "-18-east-flank", new Vector3(88f, 32f, 70f), Quaternion.Euler(30f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-19-battery", Eye(90f, 30f), Quaternion.Euler(4f, 10f, 0f), 0f);
        Shoot(folder, prefix + "-20-map-edge", Eye(60f, SpawnZ + 12f) + Vector3.up * 2f, Quaternion.Euler(3f, 10f, 0f), 0f);
        Shoot(folder, prefix + "-39-no-mans-land-west", Eye(10f, FrontZ - 18f), Quaternion.Euler(1f, 195f, 0f), 0f);
        Shoot(folder, prefix + "-40-no-mans-land-low", new Vector3(110f, GroundAt(110f, 118f) + 7f, 118f), Quaternion.Euler(7f, 215f, 0f), 0f);
        Shoot(folder, prefix + "-41-brook-west", new Vector3(-58f, GroundAt(-58f, 2f) + 6f, 0f), Quaternion.Euler(16f, 62f, 0f), 0f);
        Shoot(folder, prefix + "-42-canal-head", new Vector3(31f, 6f, 1f), Quaternion.Euler(18f, 270f, 0f), 0f);
        Shoot(folder, prefix + "-43-brook-east", new Vector3(78f, 11f, 5f), Quaternion.Euler(20f, 118f, 0f), 0f);
        Shoot(folder, prefix + "-44-brook-road", new Vector3(127f, GroundAt(127f, -10f) + 4f, -8f), Quaternion.Euler(16f, 236f, 0f), 0f);
        Shoot(folder, prefix + "-46-footbridge", new Vector3(FootbridgeX[0] - 7f, GroundAt(FootbridgeX[0] - 7f, 4f) + 2.6f, 4f), Quaternion.Euler(12f, 48f, 0f), 0f);
        Shoot(folder, prefix + "-45-middle-from-above", new Vector3(45f, 60f, 0f), Quaternion.Euler(90f, 0f, 0f), 75f);
        Shoot(folder, prefix + "-26-no-mans-land", Eye(45f, FrontZ - 4f) + Vector3.up * 1f, Quaternion.Euler(3f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-27-far-front-west", Eye(-40f, FrontZ + 3f) + Vector3.up * 2f, Quaternion.Euler(3f, 265f, 0f), 0f);
        Shoot(folder, prefix + "-28-old-line", Eye(10f, OldLineZ + 12f) + Vector3.up * 1f, Quaternion.Euler(4f, 160f, 0f), 0f);
        Shoot(folder, prefix + "-29-east-flank-wire", Eye(128f, FrontZ + 18f) + Vector3.up * 9f, Quaternion.Euler(16f, 195f, 0f), 0f);
        Shoot(folder, prefix + "-30-west-flank-wire", Eye(-40f, FrontZ + 24f) + Vector3.up * 9f, Quaternion.Euler(16f, 165f, 0f), 0f);
        Shoot(folder, prefix + "-31-flank-wire-overhead", new Vector3(110f, 60f, 95f), Quaternion.Euler(55f, 200f, 0f), 0f);
        Shoot(folder, prefix + "-32-front-past-the-line-east", new Vector3(118f, 20f, 112f), Quaternion.Euler(12f, 74f, 0f), 0f);
        Shoot(folder, prefix + "-33-front-past-the-line-west", new Vector3(-12f, 20f, 112f), Quaternion.Euler(12f, -74f, 0f), 0f);
        Shoot(folder, prefix + "-34-finished-bay", Eye(20.6f, FrontZ + 0.5f), Quaternion.Euler(4f, 90f, 0f), 0f);
        Shoot(folder, prefix + "-35-finished-bay-above", new Vector3(24f, GroundAt(24f, FrontZ) + 9f, FrontZ + 11f), Quaternion.Euler(36f, 175f, 0f), 0f);
        Shoot(folder, prefix + "-36-communication-trench", Eye(Junctions[1].bend + 5f, SpawnZ - 21f), Quaternion.Euler(3f, -28f, 0f), 0f);
        Shoot(folder, prefix + "-47-spawn-line-plan", new Vector3(45f, 120f, SpawnZ - 34f), Quaternion.Euler(90f, 0f, 0f), 50f);
        Shoot(folder, prefix + "-48-junction-above", new Vector3(Junctions[1].bend, GroundAt(Junctions[1].bend, SpawnZ) + 17f, SpawnZ + 9f), Quaternion.Euler(50f, 180f, 0f), 0f);
        {
            (Vector2 step, Vector2 turn) = firingLanes[1];
            Vector2 way = (turn - step).normalized, at = step + way * 1.5f;
            Shoot(folder, prefix + "-49-rifle-step", new Vector3(at.x, GroundAt(at.x, at.y) + 2.32f, at.y), Quaternion.Euler(4f, FacingYaw(way), 0f), 0f);
            var mouth = new Vector2(Junctions[1].mouth, SpawnZ);
            Vector2 leg = (turn - mouth).normalized, stand = mouth + leg * 0.5f;
            Shoot(folder, prefix + "-50-barricade", Eye(stand.x, stand.y), Quaternion.Euler(4f, FacingYaw(leg), 0f), 0f);
        }
        foreach ((string shot, int which) in new[] { ("51-way-spawn-bunker", 3), ("52-way-front-bunker", 0), ("53-way-flank-bunker", 7) })
        {
            Trench way = coveredWays[which].way;
            Vector2 stand = way.PointAt(way.Length - 6.5f), door = way.PointAt(way.Length), above = way.PointAt(way.Length - 9f) + (stand - door).normalized * 9f + new Vector2(5f, 0f);
            Shoot(folder, prefix + "-" + shot, Eye(stand.x, stand.y), Quaternion.Euler(-3f, FacingYaw(door - stand), 0f), 0f);
            Vector2 look = door - above;
            Shoot(folder, prefix + "-" + shot + "-above", new Vector3(above.x, GroundAt(above.x, above.y) + 13f, above.y), Quaternion.Euler(36f, FacingYaw(look), 0f), 0f);
        }

        Shoot(folder, prefix + "-54-light-railway", Eye(44.5f, 226f), Quaternion.Euler(9f, 204f, 0f), 0f);
        Shoot(folder, prefix + "-55-light-railway-branch", Eye(43f, 211f) + Vector3.up * 3.4f, Quaternion.Euler(19f, 262f, 0f), 0f);
        GameObject signs = GameObject.Find("Trench Signs");
        if (signs != null && signs.transform.childCount > 1)
        {
            Transform sign = signs.transform.GetChild(1);
            Shoot(folder, prefix + "-57-trench-sign", sign.position - sign.forward * 2.4f + Vector3.up * 0.15f, Quaternion.LookRotation(Vector3.ProjectOnPlane(sign.forward, Vector3.up)), 0f);
        }
        Shoot(folder, prefix + "-56-light-railway-end", Eye(42f, 175.5f), Quaternion.Euler(10f, 196f, 0f), 0f);
        Shoot(folder, prefix + "-37-spawn-trench-ramp", Eye(45f, SpawnZ - 6f), Quaternion.Euler(8f, 0f, 0f), 0f);
        Shoot(folder, prefix + "-38-spawn-trench-above", new Vector3(20f, GroundAt(20f, SpawnZ) + 14f, SpawnZ - 17f), Quaternion.Euler(36f, 20f, 0f), 0f);
        Shoot(folder, prefix + "-21-viaduct-length", Eye(72f, 52f) + Vector3.up * 4f, Quaternion.Euler(8f, 196f, 0f), 0f);
        Shoot(folder, prefix + "-12-bunker-door", Eye(25f, SpawnZ - 4f), Quaternion.Euler(8f, 180f, 0f), 0f);
        Shoot(folder, prefix + "-9-central-base", Eye(45f, -(SpawnZ + 13f)) + Vector3.up * 3f, Quaternion.Euler(10f, 0f, 0f), 0f);
        TrenchLifeShots(folder, prefix);
    }

    private static Vector3 Eye(float x, float z)
    {
        return new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y + 1.65f, z);
    }

    private static void Shoot(string folder, string name, Vector3 position, Quaternion rotation, float orthoSize)
    {
        GameObject go = new GameObject("ShotCamera");
        Camera cam = go.AddComponent<Camera>();
        go.transform.SetPositionAndRotation(position, rotation);
        cam.orthographic = orthoSize > 0f;
        cam.orthographicSize = orthoSize;
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 2000f;
        RenderTexture rt = new RenderTexture(1600, 1000, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
