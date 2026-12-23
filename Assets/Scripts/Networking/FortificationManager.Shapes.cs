using System.Collections.Generic;
using UnityEngine;

// What a structure looks like, how big it is, what of it is solid and where it
// may stand. The blueprint, the finished piece, the server's distances and the
// wire's teeth all go by the same measurements, taken from the model itself.
public partial class FortificationManager
{
    [Header("Placement Limits")]
    [Tooltip("No structure may be placed within this horizontal distance of any team spawn point.")]
    public float spawnNoBuildRadius = 5f;

    [Tooltip("The same round the spawn points at an objective.")]
    public float objectiveSpawnNoBuildRadius = 2f;

    [Tooltip("Floors/roofs within this height of the ground need no other support (a roof over a dug trench).")]
    public float maxUnsupportedHeight = 3.5f;

    [Tooltip("Absolute ceiling for floors/roofs above the ground, however they are chained.")]
    public float maxPlacementHeight = 6f;

    public static bool IsWire(FortificationType type)
    {
        return type == FortificationType.LowWire || type == FortificationType.HighWire;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ---- The model ----

    // A ladder leans away from the man who puts it up.
    public const float LadderLean = 17f;

    private static Vector3 ModelScale(FortificationType type)
    {
        switch (type)
        {
            case FortificationType.HighWire: return Vector3.one * 1.3f;
            case FortificationType.DuckBoards: return new Vector3(2f, 1f, 1f); // wide enough for two men
            default: return Vector3.one;
        }
    }

    private static Quaternion ModelTurn(FortificationType type)
    {
        return type == FortificationType.Ladder ? Quaternion.Euler(LadderLean, 0f, 0f) : Quaternion.identity;
    }

    private static readonly Bounds FallbackShape = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 0.5f));
    private static readonly Dictionary<FortificationType, Bounds> shapes = new Dictionary<FortificationType, Bounds>();

    // Its size in its own axes, from the model as it is shown. A roof hangs on
    // its corner (it is placed by the edge that is lined up with a wall), all
    // else on the middle of its foot.
    public static Bounds ShapeOf(FortificationType type)
    {
        if (shapes.TryGetValue(type, out Bounds known))
        {
            return known;
        }

        GameObject prefab = PrefabOf(type);
        Bounds shape = prefab != null ? Measure(prefab.transform, Matrix4x4.TRS(Vector3.zero, ModelTurn(type), ModelSize(type, prefab))) : FallbackShape;

        if (type == FortificationType.CorrugatedRoof && prefab != null)
        {
            shape.center = shape.extents;
        }

        shapes[type] = shape;
        return shape;
    }

    private static GameObject PrefabOf(FortificationType type)
    {
        FortificationVisuals visuals = FortificationVisuals.Load();
        return visuals != null ? visuals.GetPrefab(type) : null;
    }

    private static Vector3 ModelSize(FortificationType type, GameObject prefab)
    {
        return Vector3.Scale(prefab.transform.localScale, ModelScale(type));
    }

    // Everything drawn under a model, seen from its root and moved by placed.
    private static Bounds Measure(Transform model, Matrix4x4 placed)
    {
        var shape = new Bounds();
        bool any = false;
        Matrix4x4 toRoot = placed * model.worldToLocalMatrix;

        foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (part.sharedMesh == null)
            {
                continue;
            }

            Bounds own = part.sharedMesh.bounds;
            Matrix4x4 toHere = toRoot * part.transform.localToWorldMatrix;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = toHere.MultiplyPoint3x4(own.center
                    + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));

                if (any) shape.Encapsulate(corner); else shape = new Bounds(corner, Vector3.zero);
                any = true;
            }
        }

        return any ? shape : FallbackShape;
    }

    // The model under an empty of its own, so that it can be bigger, lean or hang
    // on a corner while the structure's own axes stay plain. Nothing on it is
    // solid; a gray box stands in for a missing model.
    public static GameObject BuildVisual(FortificationType type, Vector3 position, Quaternion rotation)
    {
        GameObject prefab = PrefabOf(type);
        var root = new GameObject("Structure");
        root.transform.SetPositionAndRotation(position, rotation);
        GameObject model;

        if (prefab != null)
        {
            model = Instantiate(prefab, root.transform);
            model.name = prefab.name;
            model.transform.localRotation = ModelTurn(type);
            model.transform.localScale = ModelSize(type, prefab);
            model.transform.localPosition = type == FortificationType.CorrugatedRoof
                ? -Measure(prefab.transform, Matrix4x4.Scale(ModelSize(type, prefab))).min
                : Vector3.zero;
        }
        else
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = FallbackShape.center;
            model.transform.localScale = FallbackShape.size;
        }

        // At once: gone only at the end of the frame, a blueprint would stop
        // bullets till then. Of an arch or a tangle of wire one of the model's
        // own is kept (AddGameplayColliders), switched off for now.
        Collider kept = null;

        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
        {
            if (ModelIsSolid(type) && collider is MeshCollider && (kept == null || collider.name.EndsWith("LOD2")))
            {
                if (kept != null)
                {
                    DestroyImmediate(kept);
                }

                kept = collider;
                kept.enabled = false;
                continue;
            }

            DestroyImmediate(collider);
        }

        foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            DestroyImmediate(body);
        }

        return root;
    }

    // No box fits these: men walk under the arch, bullets go between the strands.
    private static bool ModelIsSolid(FortificationType type)
    {
        return type == FortificationType.CorrugatedRoof || type == FortificationType.HighWire;
    }

    // ---- What is solid ----

    // The world stops at this layer, bullets and looks do not.
    private const int UnseenLayer = 2;

    // Switched off until the structure is finished (FortificationStructure.SetComplete).
    private static void AddGameplayColliders(GameObject root, FortificationType type)
    {
        Bounds shape = ShapeOf(type);
        Vector3 middle = shape.center, size = shape.size;

        switch (type)
        {
            case FortificationType.LowWire:
                // Stepped over; what a bullet or an axe hits is its foot.
                AddBox(root, new Vector3(middle.x, 0.08f, middle.z), new Vector3(size.x, 0.16f, Mathf.Max(0.3f, size.z)), false);
                AddBox(root, middle, size, true);
                root.AddComponent<WireSlowZone>();
                break;

            case FortificationType.HighWire:
            {
                // Bullets meet the wire itself. A man gets into it and no further.
                var barrier = new GameObject("Barrier") { layer = UnseenLayer };
                barrier.transform.SetParent(root.transform, false);
                AddBox(barrier, middle, new Vector3(size.x, size.y, 0.3f), false);
                AddBox(root, middle, size, true);
                root.AddComponent<WireSlowZone>();
                NeedsModel(root, middle, size);
                break;
            }

            case FortificationType.CorrugatedRoof:
                NeedsModel(root, middle, size);
                break;

            case FortificationType.DuckBoards:
                AddBox(root, middle, size, false);
                // The room over the planks: whoever stands in it walks faster.
                AddBox(root, new Vector3(middle.x, shape.max.y + 0.9f, middle.z), new Vector3(size.x, 1.8f, size.z), true);
                root.AddComponent<DuckBoardSpeedZone>();
                break;

            case FortificationType.Ladder:
            {
                // On the model, so that it leans with it.
                GameObject model = root.transform.GetChild(0).gameObject;
                Bounds own = Measure(model.transform, Matrix4x4.identity);
                AddBox(model, own.center, own.size, false);
                model.AddComponent<LadderClimbZone>().Measured(own);
                break;
            }

            default:
                AddBox(root, middle, size, false);
                break;
        }
    }

    // A model without a collider of its own gets a box after all.
    private static void NeedsModel(GameObject root, Vector3 middle, Vector3 size)
    {
        if (root.GetComponentInChildren<MeshCollider>(true) == null)
        {
            AddBox(root, middle, size, false);
        }
    }

    private static void AddBox(GameObject on, Vector3 center, Vector3 size, bool isTrigger)
    {
        BoxCollider box = on.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.isTrigger = isTrigger;
        box.enabled = false;
    }

    // ---- Blueprints ----

    private static readonly Dictionary<Color, Material> holograms = new Dictionary<Color, Material>();

    // One see-through material per colour, for every blueprint.
    public static Material Hologram(Color colour)
    {
        if (!holograms.TryGetValue(colour, out Material material) || material == null)
        {
            material = new Material(Shader.Find("Sprites/Default")) { color = colour };
            holograms[colour] = material;
        }

        return material;
    }

    public static void Dress(Renderer part, Material material)
    {
        var materials = new Material[part.sharedMaterials.Length];

        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = material;
        }

        part.sharedMaterials = materials;
    }

    // ---- Where it may stand ----

    private static readonly RaycastHit[] solidHits = new RaycastHit[48];

    // The first solid thing along a ray, men and ladders not counted: nothing is
    // built on somebody's head.
    public static bool FirstSolid(Vector3 from, Vector3 way, float far, out RaycastHit first)
    {
        int count = Physics.RaycastNonAlloc(from, way, solidHits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        first = default;
        float nearest = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider solid = solidHits[i].collider;

            if (solidHits[i].distance >= nearest || solid is CharacterController
                || solid.GetComponentInParent<PlayerNetworkSetup>() != null || solid.GetComponentInParent<HealthComponent>() != null
                || solid.GetComponentInParent<GarrisonBody>() != null || solid.GetComponentInParent<LadderClimbZone>() != null)
            {
                continue;
            }

            nearest = solidHits[i].distance;
            first = solidHits[i];
        }

        return nearest < float.MaxValue;
    }

    // Shared by the blueprint and the server. at: where the builder put it, on
    // the ground or on what is there; feet: where he stands. stands: where the
    // piece will be, also when it is refused. room: metres of grace.
    public bool TryPlace(FortificationType type, Vector3 at, float yaw, Vector3 feet, float room, out Vector3 stands, out string refusal)
    {
        stands = at;
        refusal = null;

        if (Vector3.Distance(feet, at) > maxPlaceDistance + room)
        {
            refusal = "TOO FAR";
        }

        if (!KeepsPlacedHeight(type))
        {
            if (!FirstSolid(at + Vector3.up * 0.35f, Vector3.down, 3f, out RaycastHit ground))
            {
                refusal ??= "NO GROUND THERE";
                return false;
            }

            bool onStructure = ground.collider.GetComponentInParent<FortificationStructure>() != null;
            stands = ground.point;

            // Not on a cliff face. A structure's top is flat, and a ladder is
            // for steep places.
            if (!onStructure && type != FortificationType.Ladder && Vector3.Angle(ground.normal, Vector3.up) > maxGroundAngle)
            {
                refusal ??= "GROUND TOO STEEP";
            }

            if (LockedToDigLimit(type))
            {
                if (onStructure)
                {
                    refusal ??= "TRENCH WALLS GO ON THE GROUND";
                }
                else
                {
                    stands.y = TrenchWallBaseY(stands, yaw);
                }
            }
        }
        else if (!InSight(type, stands, yaw, feet + Vector3.up * 1.6f))
        {
            refusal ??= "SOMETHING IS IN THE WAY";
        }
        else if (!IsSupported(type, stands, yaw))
        {
            refusal ??= "NOTHING TO HOLD IT UP THERE";
        }

        if (IsOnASpawn(type, stands, yaw))
        {
            refusal ??= "TOO CLOSE TO A SPAWN POINT";
        }

        if (refusal == null && !HasRoomFor(type, stands))
        {
            refusal = IsWire(type) ? "WIRE ALREADY HERE — OFFSET IT"
                : KeepsPlacedHeight(type) ? "ALREADY ONE HERE" : "STACK LIMIT (MAX " + maxSameTypeStack + ")";
        }

        return refusal == null;
    }

    private bool HasRoomFor(FortificationType type, Vector3 stands)
    {
        BuildRules.SamePlace(IsWire(type), KeepsPlacedHeight(type), maxSameTypeStack, stackCheckRadius, out int most, out float radius, out float height);
        int there = 0;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type == type && Mathf.Abs(structure.transform.position.y - stands.y) <= height
                && HorizontalDistance(structure.transform.position, stands) <= radius)
            {
                there++;
            }
        }

        return there < most;
    }

    // Any of it: a sheet's corner may be behind the one it is put beside.
    private static bool InSight(FortificationType type, Vector3 stands, float yaw, Vector3 eye)
    {
        Bounds shape = ShapeOf(type);
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);

        for (int i = 0; i < 5; i++)
        {
            Vector3 spot = shape.center;
            spot.y = 0.05f;

            if (i > 0)
            {
                spot += new Vector3(shape.extents.x * 0.95f * ((i & 1) * 2 - 1), 0f, shape.extents.z * 0.95f * ((i & 2) - 1));
            }

            spot = stands + turn * spot;

            if (ServerValidation.HasLineOfSight(eye, spot + Vector3.up * 0.3f) || ServerValidation.HasLineOfSight(eye, spot))
            {
                return true;
            }
        }

        return false;
    }

    // A floor or roof must sit near the ground, or beside finished work, and
    // never above the absolute ceiling — this is what stops a staircase of
    // floors up a cliff face or out of the map.
    private bool IsSupported(FortificationType type, Vector3 stands, float yaw)
    {
        Terrain terrain = Terrain.activeTerrain;

        if (terrain == null)
        {
            return true;
        }

        Vector3 middle = stands + Quaternion.Euler(0f, yaw, 0f) * ShapeOf(type).center;
        float height = stands.y - terrain.SampleHeight(middle) - terrain.transform.position.y;

        if (height > maxPlacementHeight)
        {
            return false;
        }

        if (height <= maxUnsupportedHeight)
        {
            return true;
        }

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.complete && structure.DistanceTo(middle) <= 2f)
            {
                return true;
            }
        }

        return false;
    }

    private List<(Vector3 at, float radius)> spawns;

    // Where men come in, at the bases and at the objectives.
    private bool IsOnASpawn(FortificationType type, Vector3 stands, float yaw)
    {
        if (spawns == null)
        {
            spawns = new List<(Vector3, float)>();

            foreach (TeamSpawnArea area in FindObjectsByType<TeamSpawnArea>())
            {
                if (area.transform.childCount == 0)
                {
                    spawns.Add((area.transform.position, spawnNoBuildRadius));
                }

                foreach (Transform point in area.transform)
                {
                    spawns.Add((point.position, spawnNoBuildRadius));
                }
            }

            foreach (ObjectiveCaptureZone zone in FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include))
            {
                foreach (Transform[] points in new[] { zone.alliedSpawnPoints, zone.centralSpawnPoints })
                {
                    foreach (Transform point in points ?? new Transform[0])
                    {
                        if (point != null)
                        {
                            spawns.Add((point.position, objectiveSpawnNoBuildRadius));
                        }
                    }
                }
            }
        }

        Bounds shape = ShapeOf(type);
        Quaternion back = Quaternion.Euler(0f, -yaw, 0f);

        foreach ((Vector3 at, float radius) in spawns)
        {
            Vector3 local = back * (at - stands);

            if (BuildRules.DistanceToBox(local.x, 0f, local.z, shape.min.x, 0f, shape.min.z, shape.max.x, 0f, shape.max.z) < radius)
            {
                return true;
            }
        }

        return false;
    }

    // ---- The server's own measurements ----

    // Where a structure sits after settling into the terrain. The record keeps
    // the point it was placed at; this works out the height as the structure
    // itself does, and again only once the ground near it has changed.
    private static Vector3 Settled(StructureRecord record)
    {
        if (record.inFlight || KeepsPlacedHeight(record.type) || LockedToDigLimit(record.type))
        {
            return record.position;
        }

        if (!record.settledKnown)
        {
            record.settled = record.position;
            record.settledKnown = true;

            if (FortificationStructure.TryGetTerrainSurfaceY(record.type, record.position, record.yaw, out float surfaceY))
            {
                record.settled.y = surfaceY + record.terrainOffset;
            }
        }

        return record.settled;
    }

    // From a point to the nearest bit of it.
    private static float DistanceTo(StructureRecord record, Vector3 point)
    {
        Vector3 at = Quaternion.Euler(0f, -record.yaw, 0f) * (point - Settled(record));
        Bounds shape = ShapeOf(record.type);
        return BuildRules.DistanceToBox(at.x, at.y, at.z, shape.min.x, shape.min.y, shape.min.z, shape.max.x, shape.max.y, shape.max.z);
    }

    // How far a placement sits above the terrain under its footprint. Uses
    // the same sampling the structure settles with, so a freshly placed
    // structure does not immediately shift.
    private static float HeightAboveTerrain(FortificationType type, Vector3 position, float yaw)
    {
        return FortificationStructure.TryGetTerrainSurfaceY(type, position, yaw, out float surfaceY)
            ? Mathf.Max(0f, position.y - surfaceY)
            : 0f;
    }

    // What stood on a structure that is gone comes down on what is under it, and
    // what stood on that with it. Floors and roofs hold where they were put.
    private void ServerDropWhatStoodOn(StructureRecord gone)
    {
        var falling = new List<StructureRecord> { gone };

        for (int i = 0; i < falling.Count; i++)
        {
            StructureRecord under = falling[i];

            foreach (StructureRecord above in serverStructures)
            {
                if (falling.Contains(above) || above.inFlight || KeepsPlacedHeight(above.type) || LockedToDigLimit(above.type)
                    || !StandsOn(above, under))
                {
                    continue;
                }

                falling.Add(above);
            }
        }

        falling.RemoveAt(0);

        if (falling.Count == 0)
        {
            return;
        }

        // From the lowest up: each on the highest thing left under it.
        falling.Sort((a, b) => Settled(a).y.CompareTo(Settled(b).y));
        var moving = new HashSet<StructureRecord>(falling) { gone };

        foreach (StructureRecord piece in falling)
        {
            Vector3 at = Settled(piece);
            float floor = FloorWithout(at, moving);

            foreach (StructureRecord down in falling)
            {
                // Those that have come down already carry the next.
                if (!moving.Contains(down) && StandsOver(piece, down))
                {
                    floor = Mathf.Max(floor, Settled(down).y + ShapeOf(down.type).max.y);
                }
            }

            moving.Remove(piece);

            if (floor >= at.y - 0.02f)
            {
                continue;
            }

            piece.position = new Vector3(at.x, floor, at.z);
            piece.terrainOffset = HeightAboveTerrain(piece.type, piece.position, piece.yaw);
            piece.settledKnown = false;
            BroadcastFooting(piece.id, piece.terrainOffset);
        }
    }

    // Its foot on the other's top, more or less.
    private static bool StandsOn(StructureRecord above, StructureRecord under)
    {
        float top = Settled(under).y + ShapeOf(under.type).max.y;
        return Mathf.Abs(Settled(above).y - top) < 0.35f && StandsOver(above, under);
    }

    private static bool StandsOver(StructureRecord above, StructureRecord under)
    {
        Vector3 at = Settled(above);
        at.y = Settled(under).y + ShapeOf(under.type).center.y;
        return DistanceTo(under, at) < 0.05f;
    }

    // What is solid under a point, those structures not counted.
    private float FloorWithout(Vector3 at, HashSet<StructureRecord> without)
    {
        var ids = new HashSet<int>();

        foreach (StructureRecord record in without)
        {
            ids.Add(record.id);
        }

        float floor = float.MinValue;

        foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 0.3f, Vector3.down, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            FortificationStructure structure = hit.collider.GetComponentInParent<FortificationStructure>();

            if (hit.point.y > floor && hit.point.y < at.y + 0.3f && (structure == null || !ids.Contains(structure.id))
                && !(hit.collider is CharacterController) && hit.collider.GetComponentInParent<PlayerNetworkSetup>() == null
                && hit.collider.GetComponentInParent<GarrisonBody>() == null)
            {
                floor = hit.point.y;
            }
        }

        return floor > float.MinValue ? floor : at.y;
    }
}
