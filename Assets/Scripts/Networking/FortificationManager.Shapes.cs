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

    // Never two on top of each other.
    private static bool OnePerPlace(FortificationType type)
    {
        return IsWire(type) || type == FortificationType.FireStep || type == FortificationType.DuckBoards;
    }

    // What may be put on top of a finished or planned piece. Everything else goes on
    // the ground, or on what the map has there.
    private static bool MayStandOn(FortificationType type, FortificationType under)
    {
        switch (under)
        {
            case FortificationType.MakeshiftFloor:
                return true;
            case FortificationType.DuckBoards:
                return type == FortificationType.FireStep || type == FortificationType.Ladder || type == FortificationType.Sandbags;
            case FortificationType.FireStep:
                return type == FortificationType.Ladder;
            case FortificationType.Sandbags:
            case FortificationType.TrenchWall:
                return type == FortificationType.Sandbags;
            default:
                return false;
        }
    }

    // Things that lie or stand on the ground: not in the wire, nor wire over them.
    private static bool KeepsOutOfWire(FortificationType type)
    {
        return type == FortificationType.DuckBoards || type == FortificationType.FireStep || type == FortificationType.Sandbags;
    }

    private static bool Overlaps(FortificationType type, Vector3 stands, float yaw, Vector2 span, out FortificationType with)
    {
        with = type;

        if (!IsWire(type) && !KeepsOutOfWire(type))
        {
            return false;
        }

        Bounds own = ShapeOf(type, span);
        Vector3 middle = stands + Quaternion.Euler(0f, yaw, 0f) * own.center;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (!(IsWire(type) ? KeepsOutOfWire(structure.type) : IsWire(structure.type)))
            {
                continue;
            }

            Bounds other = structure.Shape;
            Transform there = structure.transform;
            Vector3 its = there.position + Quaternion.Euler(0f, there.eulerAngles.y, 0f) * other.center;

            if (Mathf.Abs(its.y - middle.y) < own.extents.y + other.extents.y - 0.05f
                && BuildRules.Overlap(middle.x, middle.z, own.extents.x, own.extents.z, yaw, its.x, its.z, other.extents.x, other.extents.z, there.eulerAngles.y, 0.15f))
            {
                with = structure.type;
                return true;
            }
        }

        return false;
    }

    // Fire steps stand in one another in the corner of a trench, both on its floor.
    public static FortificationType? RunsInto(FortificationType type)
    {
        return type == FortificationType.FireStep ? type : (FortificationType?)null;
    }

    // ---- Sandbags are two halves ----
    // The blueprint is of the whole; what is built are its left and its right half, each
    // with its own health, footing and place in the list. Whoever finds one half missing
    // can put just that one back. span.x: -1 the left (towards -x), 1 the right.

    public static bool ComesInHalves(FortificationType type) => type == FortificationType.Sandbags;

    public static bool IsHalf(FortificationType type, Vector2 span) => ComesInHalves(type) && span.x != 0f;

    // From the middle of a half to the middle of the whole.
    public const float HalfStep = 0.7625f;      // a quarter of its 3.05 m (TrenchKitSetup.BagsLong)

    // Where the other half of this one is or was.
    public static Vector3 OtherHalf(Vector3 half, float yaw, Vector2 span)
    {
        return half - Quaternion.Euler(0f, yaw, 0f) * new Vector3(span.x * HalfStep * 2f, 0f, 0f);
    }

    // Alone: an L, tidy at both ends. Joined: its rows go into those of its other half.
    // Carrying: alone, but with more bags on it, so straight up at both ends.
    public enum HalfLook { Alone, Joined, Carrying }

    public static void ShowHalf(GameObject root, HalfLook look)
    {
        for (int i = 0; i < root.transform.childCount; i++)
        {
            GameObject model = root.transform.GetChild(i).gameObject;

            if (model.activeSelf != (i == (int)look))
            {
                model.SetActive(i == (int)look);
            }
        }
    }

    // By the finished sandbags beside it and on it.
    public static HalfLook LookOf(Vector3 half, float yaw, Vector2 span)
    {
        Vector3 there = OtherHalf(half, yaw, span);
        HalfLook look = HalfLook.Alone;

        foreach (FortificationStructure other in FortificationStructure.All)
        {
            if (!ComesInHalves(other.type) || !other.complete)
            {
                continue;
            }

            Vector3 at = other.transform.position;

            if (other.span.x * span.x < 0f && Mathf.Abs(at.y - there.y) < 0.3f && HorizontalDistance(at, there) < 0.25f
                && Mathf.Abs(Mathf.DeltaAngle(other.transform.eulerAngles.y, yaw)) < 12f)
            {
                return HalfLook.Joined;
            }

            if (Mathf.Abs(at.y - half.y - other.Shape.max.y) < 0.3f && HorizontalDistance(at, half) < HalfStep)
            {
                look = HalfLook.Carrying;
            }
        }

        return look;
    }

    // It is finished: from now on two pieces. Each stays at the height it was built at,
    // or comes down if there is nothing under it.
    private void ServerSplit(StructureRecord whole)
    {
        Vector3 middle = Settled(whole);
        var itself = new HashSet<StructureRecord> { whole };

        foreach (float side in new[] { -1f, 1f })
        {
            var span = new Vector2(side, 0f);
            Vector3 at = middle + Quaternion.Euler(0f, whole.yaw, 0f) * new Vector3(side * HalfStep, 0f, 0f);
            float floor = FloorWithout(at, itself);
            bool hangs = floor < at.y - 0.35f;
            at.y = hangs ? floor : at.y;

            var half = new StructureRecord
            {
                id = nextStructureId++,
                type = whole.type,
                team = whole.team,
                position = at,
                yaw = whole.yaw,
                span = span,
                progress = 1f,
                health = GetMaxHealth(whole.type, span),
                placerClientId = whole.placerClientId,
                terrainOffset = NeverSettles(whole.terrainOffset) && !hangs ? OnAWall : HeightAboveTerrain(whole.type, at, whole.yaw, span),
                buildCheckpoint = 0.75f,
                mapPlaced = whole.mapPlaced
            };

            serverStructures.Add(half);
            BroadcastSpawnStructure(half);
        }
    }

    // To feel for the ground from here: over the sandbags if that is inside of some.
    private static Vector3 Over(FortificationType type, Vector3 from)
    {
        if (ComesInHalves(type))
        {
            foreach (FortificationStructure bags in FortificationStructure.All)
            {
                if (bags.complete && ComesInHalves(bags.type) && bags.DistanceTo(from) <= 0f)
                {
                    from.y = Mathf.Max(from.y, bags.transform.position.y + bags.Shape.max.y + 0.05f);
                }
            }
        }

        return from;
    }

    private static List<(float, float, float)> Halves(Vector3 at, float yaw, Vector2 span)
    {
        var halves = new List<(float, float, float)>();

        if (span.x != 0f)
        {
            halves.Add((at.x, at.y, at.z));
            return halves;
        }

        Vector3 off = Quaternion.Euler(0f, yaw, 0f) * new Vector3(HalfStep, 0f, 0f);
        halves.Add((at.x - off.x, at.y, at.z - off.z));
        halves.Add((at.x + off.x, at.y, at.z + off.z));
        return halves;
    }

    // How many of its kind are in this place already. there: all of its kind.
    private int HowManyThere(FortificationType type, Vector3 stands, float yaw, Vector2 span, List<(Vector3 at, float yaw, Vector2 span)> there)
    {
        if (ComesInHalves(type))
        {
            BuildRules.SamePlace(OnePerPlace(type), KeepsPlacedHeight(type), maxSameTypeStack, stackCheckRadius, out _, out _, out float height);
            var halves = new List<(float, float, float)>();

            foreach ((Vector3 at, float yaw, Vector2 span) other in there)
            {
                if (HorizontalDistance(other.at, stands) < 4f)
                {
                    halves.AddRange(Halves(other.at, other.yaw, other.span));
                }
            }

            return BuildRules.Storeys(Halves(stands, yaw, span), halves, height);
        }

        int count = 0;

        foreach ((Vector3 at, float yaw, Vector2 span) other in there)
        {
            count += InTheSamePlace(type, stands, yaw, span, other.at, other.yaw, other.span) ? 1 : 0;
        }

        return count;
    }

    // The bags on top of a trench wall lie unevenly: these are pressed in between.
    private const float BagsSink = 0.16f;

    // Sandbags on a trench wall go up and down with nothing: the wall never moves.
    private const float OnAWall = -9f;

    public static bool NeverSettles(float offset) => offset <= OnAWall;

    private static bool StandsOnAWall(FortificationType type, Vector3 stands)
    {
        return type == FortificationType.Sandbags && FirstSolid(stands + Vector3.up * 0.35f, Vector3.down, 3f, out RaycastHit under)
            && WallUnder(under.collider.GetComponentInParent<FortificationStructure>(), 0);
    }

    // It, or the sandbags on it.
    private static bool WallUnder(FortificationStructure piece, int storeys)
    {
        if (piece == null || IsTrenchWall(piece.type))
        {
            return piece != null;
        }

        return piece.type == FortificationType.Sandbags && storeys < 3
            && FirstSolid(piece.transform.position + Vector3.down * 0.05f, Vector3.down, 1f, out RaycastHit under)
            && WallUnder(under.collider.GetComponentInParent<FortificationStructure>(), storeys + 1);
    }

    // Pieces that are laid end to end.
    public static bool GoesInLine(FortificationType type)
    {
        return IsWire(type) || type == FortificationType.TrenchWall || type == FortificationType.Sandbags
            || type == FortificationType.DuckBoards || type == FortificationType.FireStep;
    }

    // Along the piece, from its middle to where the next one begins (a timber
    // wall's end post stands in the next wall's), in its own axes.
    public static Vector3 HalfLine(FortificationType type)
    {
        Bounds shape = ShapeOf(type);
        float overlap = IsTrenchWall(type) ? 0.1f : 0f;
        return shape.size.z > shape.size.x
            ? new Vector3(0f, 0f, shape.extents.z - overlap)
            : new Vector3(shape.extents.x - overlap, 0f, 0f);
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b)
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

    // Made to measure, between two points: its span is how long it is over the ground
    // and how much higher at its far end. No span: the usual size.
    public static bool Stretches(FortificationType type) => type == FortificationType.CorrugatedRoof;

    private static Vector3 Stretch(Vector2 span)
    {
        return new Vector3(1f, BuildRules.RoofArch(span.x), span.magnitude / BuildRules.RoofUsual);
    }

    // A model that is made to measure: scaled, tilted, its near lower corner on the pivot.
    private static void Lay(Transform model, GameObject prefab, FortificationType type, Vector2 span)
    {
        Vector3 size = ModelSize(type, prefab);

        if (span.x > 0f)
        {
            size = Vector3.Scale(size, Stretch(span));
        }

        model.localRotation = span.x > 0f ? Quaternion.Euler(-Mathf.Atan2(span.y, span.x) * Mathf.Rad2Deg, 0f, 0f) : Quaternion.identity;
        model.localScale = size;
        model.localPosition = model.localRotation * -Measure(prefab.transform, Matrix4x4.Scale(size)).min;
    }

    // The blueprint, while its far end is still moving.
    public static void StretchVisual(GameObject root, FortificationType type, Vector2 span)
    {
        GameObject prefab = PrefabOf(type);

        if (prefab != null && root.transform.childCount > 0)
        {
            Lay(root.transform.GetChild(0), prefab, type, span);
        }
    }

    private static readonly Bounds FallbackShape = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 0.5f));
    private static readonly Dictionary<FortificationType, Bounds> shapes = new Dictionary<FortificationType, Bounds>();
    private static readonly Bounds?[] halfShapes = new Bounds?[2];

    // Its size in its own axes, from the model as it is shown. A roof hangs on
    // its corner (it is placed by the edge that is lined up with a wall), all
    // else on the middle of its foot.
    public static Bounds ShapeOf(FortificationType type, Vector2 span)
    {
        if (IsHalf(type, span))
        {
            int side = span.x < 0f ? 0 : 1;

            if (!halfShapes[side].HasValue)
            {
                GameObject half = PrefabOf(type, default, span);
                halfShapes[side] = half != null ? Measure(half.transform, Matrix4x4.Scale(ModelSize(type, half)))
                    : new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 0.5f));
            }

            return halfShapes[side].Value;
        }

        Bounds usual = ShapeOf(type);

        if (!Stretches(type) || span.x <= 0f)
        {
            return usual;
        }

        var shape = new Bounds();
        shape.SetMinMax(new Vector3(0f, Mathf.Min(0f, span.y), 0f),
            new Vector3(usual.size.x, Mathf.Max(0f, span.y) + usual.size.y * BuildRules.RoofArch(span.x), span.x));
        return shape;
    }

    public static Bounds ShapeOf(FortificationType type)
    {
        if (type == FortificationType.Dugout)
        {
            return DugoutShape;
        }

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

    private static GameObject PrefabOf(FortificationType type, Vector3 at = default, Vector2 span = default)
    {
        FortificationVisuals visuals = FortificationVisuals.Load();

        if (visuals != null && IsHalf(type, span) && visuals.sandbagHalves.Length > 0)
        {
            return visuals.sandbagHalves[0].Model(span.x < 0f);
        }

        return visuals != null ? visuals.GetPrefab(type, at) : null;
    }

    private static Vector3 ModelSize(FortificationType type, GameObject prefab)
    {
        return Vector3.Scale(prefab.transform.localScale, ModelScale(type));
    }

    // Of any piece as it stands, in metres.
    public static Bounds SizeOf(Transform piece)
    {
        return Measure(piece, Matrix4x4.Scale(piece.lossyScale));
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
    public static GameObject BuildVisual(FortificationType type, Vector3 position, Quaternion rotation, Vector2 span = default)
    {
        GameObject prefab = PrefabOf(type, position, span);
        var root = new GameObject("Structure");
        root.transform.SetPositionAndRotation(position, rotation);
        GameObject model;

        if (prefab != null)
        {
            model = Instantiate(prefab, root.transform);
            model.name = prefab.name;

            if (Stretches(type))
            {
                Lay(model.transform, prefab, type, span);
            }
            else
            {
                model.transform.localRotation = ModelTurn(type);
                model.transform.localScale = ModelSize(type, prefab);
                model.transform.localPosition = Vector3.zero;
            }

            // A structure now, no longer scenery.
            if (model.TryGetComponent(out TrenchBoards scenery))
            {
                DestroyImmediate(scenery);
            }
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

        // Half a wall of sandbags has more looks than the one (ShowHalf).
        if (IsHalf(type, span) && prefab != null)
        {
            FortificationVisuals.HalfWall[] looks = FortificationVisuals.Load().sandbagHalves;

            for (int i = 1; i < looks.Length; i++)
            {
                GameObject other = Instantiate(looks[i].Model(span.x < 0f), root.transform);
                other.name = prefab.name;
                other.SetActive(false);
            }
        }

        if (type == FortificationType.CorrugatedRoof && prefab != null)
        {
            RoofSupports.Under(root);
        }

        return root;
    }

    // No box fits these: men walk under the arch, bullets go between the strands,
    // and a fire step is walked up like a ramp.
    private static bool ModelIsSolid(FortificationType type)
    {
        return type == FortificationType.CorrugatedRoof || type == FortificationType.HighWire || type == FortificationType.FireStep
            || type == FortificationType.Dugout;
    }

    // ---- What is solid ----

    // The world stops at this layer, bullets and looks do not.
    private const int UnseenLayer = 2;

    // Switched off until the structure is finished (FortificationStructure.SetComplete).
    private static void AddGameplayColliders(GameObject root, FortificationType type, Vector2 span)
    {
        Bounds shape = ShapeOf(type, span);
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
                float foot = middle.y - size.y * 0.5f, top = Mathf.Max(middle.y + size.y * 0.5f, BuildRules.WireStopsTo);
                AddBox(barrier, new Vector3(middle.x, (foot + top) * 0.5f, middle.z), new Vector3(size.x, top - foot, 0.3f), false);

                // Bodies that are thrown go over it (they are on this layer too); the wire itself stops them.
                foreach (Collider stop in barrier.GetComponents<Collider>()) stop.excludeLayers = 1 << UnseenLayer;
                AddBox(root, middle, size, true);
                root.AddComponent<WireSlowZone>();
                NeedsModel(root, middle, size);
                break;
            }

            case FortificationType.CorrugatedRoof:
            case FortificationType.FireStep:
                NeedsModel(root, middle, size);
                break;

            case FortificationType.Dugout:
            {
                // The earth over it is the model's own.
                FortificationVisuals visuals = FortificationVisuals.Load();

                foreach (Bounds part in visuals != null ? visuals.dugoutSolid : new Bounds[0])
                {
                    AddBox(root, part.center, part.size, false);
                }

                // Switched on and off with the rubble (FortificationStructure.ShowRubble).
                foreach (Transform rubble in root.GetComponentsInChildren<Transform>(true))
                {
                    if (rubble.name == FortificationStructure.RubbleName)
                    {
                        foreach (Bounds part in visuals.rubbleSolid)
                        {
                            AddBox(rubble.gameObject, part.center, part.size, false);
                        }
                    }
                }

                break;
            }

            case FortificationType.Sandbags when IsHalf(type, span) && root.transform.childCount > 1:
            {
                FortificationVisuals.HalfWall[] looks = FortificationVisuals.Load().sandbagHalves;

                for (int i = 0; i < looks.Length; i++)
                {
                    foreach (Bounds part in looks[i].Solid(span.x < 0f))
                    {
                        AddBox(root.transform.GetChild(i).gameObject, part.center, part.size, false);
                    }
                }

                break;
            }

            case FortificationType.TrenchWall:
            {
                FortificationVisuals visuals = FortificationVisuals.Load();
                Bounds[] solid = visuals != null ? visuals.trenchWallSolid : null;

                if (solid == null || solid.Length == 0)
                {
                    solid = new[] { shape };
                }

                foreach (Bounds part in solid)
                {
                    AddBox(root, part.center, part.size, false);
                }

                break;
            }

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
    // built on somebody's head. through: pieces of this kind are not counted either.
    public static bool FirstSolid(Vector3 from, Vector3 way, float far, out RaycastHit first, FortificationType? through = null)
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

            if (through != null && solid.GetComponentInParent<FortificationStructure>() is FortificationStructure piece && piece != null && piece.type == through)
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
    public bool TryPlace(FortificationType type, Vector3 at, float yaw, Vector2 span, Vector3 feet, float room, out Vector3 stands, out string refusal,
        Team team = Team.Neutral)
    {
        if (type == FortificationType.Dugout)
        {
            return TryPlaceDugout(at, yaw, team, feet, room, out stands, out refusal);
        }

        stands = at;
        refusal = null;

        // Of what is made to measure the nearest bit counts.
        if ((Stretches(type) ? DistanceTo(type, at, yaw, span, feet + Vector3.up) : Vector3.Distance(feet, at)) > maxPlaceDistance + room)
        {
            refusal = "TOO FAR";
        }

        if (Stretches(type) && !BuildRules.RoofFits(span.x, span.y))
        {
            refusal ??= span.x > BuildRules.RoofLongest ? "TOO LONG (MAX " + BuildRules.RoofLongest.ToString("0.0") + " M)"
                : span.x < BuildRules.RoofShortest ? "TOO SHORT" : "TOO STEEP";
        }

        if (!KeepsPlacedHeight(type))
        {
            if (!FirstSolid(Over(type, at + Vector3.up * 0.35f), Vector3.down, 3f, out RaycastHit ground, RunsInto(type)))
            {
                refusal ??= "NO GROUND THERE";
                return false;
            }

            FortificationStructure under = ground.collider.GetComponentInParent<FortificationStructure>();
            bool onStructure = under != null;
            stands = ground.point;

            // Not on a cliff face. A structure's top is flat, a ladder is for
            // steep places, and a trench wall goes into the bank it holds up.
            if (!onStructure && type != FortificationType.Ladder && !LockedToDigLimit(type) && Vector3.Angle(ground.normal, Vector3.up) > maxGroundAngle)
            {
                refusal ??= "GROUND TOO STEEP";
            }

            if (LockedToDigLimit(type))
            {
                // The edge of the duckboards or a step is no hindrance.
                if (onStructure && under.type != FortificationType.DuckBoards && under.type != FortificationType.FireStep && under.type != FortificationType.OldTrenchWall
                    && under.type != FortificationType.Dugout)
                {
                    refusal ??= "TRENCH WALLS GO ON THE GROUND";
                }
                else
                {
                    // In the place of the map's old boards: as deep as those.
                    stands.y = OldBoardsAt(stands, out TrenchBoards boards) ? boards.Foot.y : TrenchWallBaseY(stands, yaw);
                }
            }
            else if (onStructure && !MayStandOn(type, under.type))
            {
                refusal ??= "NOT ON TOP OF " + GetDisplayName(under.type).ToUpperInvariant();
            }
            else if (onStructure && type == FortificationType.Sandbags && IsTrenchWall(under.type))
            {
                stands.y -= BagsSink;
            }

            // Beside its other half: level with it, if there is something under it.
            if (IsHalf(type, span) && Mathf.Abs(at.y - stands.y) < 0.35f)
            {
                stands.y = at.y;
            }
        }
        else if (Stretches(type) && !(CarriesARoof(stands, yaw, span, 0f) && CarriesARoof(stands, yaw, span, 1f)))
        {
            refusal ??= "BOTH ENDS GO ON TRENCH WALLS OR SANDBAGS";
        }
        else if (!InSight(type, stands, yaw, span, feet + Vector3.up * 1.6f))
        {
            refusal ??= "SOMETHING IS IN THE WAY";
        }
        else if (!Stretches(type) && !IsSupported(type, stands, yaw))
        {
            refusal ??= "NOTHING TO HOLD IT UP THERE";
        }

        if (IsOnASpawn(type, stands, yaw, span))
        {
            refusal ??= "TOO CLOSE TO A SPAWN POINT";
        }

        if (refusal == null && ShutsADugout(type, stands, yaw, span))
        {
            refusal = "KEEP THE WAY INTO THE DUGOUT CLEAR";
        }

        if (refusal == null && Overlaps(type, stands, yaw, span, out FortificationType with))
        {
            refusal = GetDisplayName(with).ToUpperInvariant() + " IN THE WAY";
        }

        if (refusal == null && !HasRoomFor(type, stands, yaw, span))
        {
            refusal = IsWire(type) ? "WIRE ALREADY HERE — OFFSET IT"
                : KeepsPlacedHeight(type) || OnePerPlace(type) ? "ALREADY ONE HERE" : "STACK LIMIT (MAX " + maxSameTypeStack + ")";
        }

        return refusal == null;
    }

    // ---- What a roof lies on ----

    private static readonly Collider[] underEnd = new Collider[48];

    // A trench wall, sandbags, or the map's own of either: what a roof may lie on.
    public static bool HoldsARoof(Collider solid)
    {
        FortificationStructure piece = solid.GetComponentInParent<FortificationStructure>();

        return piece != null ? piece.complete && (IsTrenchWall(piece.type) || piece.type == FortificationType.Sandbags || piece.type == FortificationType.Dugout && IsItsFront(piece, solid))
            : solid.GetComponentInParent<TrenchBoards>() != null || solid.name.Contains("Sandbag_Wall");
    }

    // One of them is right under this end of it (0 or 1).
    private static bool CarriesARoof(Vector3 stands, float yaw, Vector2 span, float end)
    {
        Bounds shape = ShapeOf(FortificationType.CorrugatedRoof, span);
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Vector3 middle = stands + turn * new Vector3(shape.center.x, end * span.y - 0.2f, end < 0.5f ? BuildRules.RoofRest : span.x - BuildRules.RoofRest);
        int count = Physics.OverlapBoxNonAlloc(middle, new Vector3(shape.extents.x * 0.6f, 0.25f, 0.25f), underEnd, turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (HoldsARoof(underEnd[i]))
            {
                return true;
            }
        }

        return false;
    }

    // ---- The map's old boards ----

    private static readonly Collider[] boardsNear = new Collider[24];

    // Scenery (TrenchBoards), not a structure: it stays where it is and a new wall
    // is put round it. The nearest to this spot.
    public static bool OldBoardsAt(Vector3 spot, out TrenchBoards boards, float reach = 0.35f)
    {
        int count = Physics.OverlapSphereNonAlloc(spot + Vector3.up * 0.3f, reach, boardsNear, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        boards = null;

        for (int i = 0; i < count; i++)
        {
            TrenchBoards there = boardsNear[i].GetComponentInParent<TrenchBoards>();

            // A structure made of the same model is a structure.
            if (there == null || there.GetComponentInParent<FortificationStructure>() != null)
            {
                continue;
            }

            float away = there.DistanceTo(spot) + 0.01f * HorizontalDistance(there.Foot, spot);

            if (away < nearest)
            {
                nearest = away;
                boards = there;
            }
        }

        return boards != null;
    }

    private bool HasRoomFor(FortificationType type, Vector3 stands, float yaw, Vector2 span)
    {
        var there = new List<(Vector3, float, Vector2)>();

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type == type)
            {
                there.Add((structure.transform.position, structure.transform.eulerAngles.y, structure.span));
            }
        }

        return HowManyThere(type, stands, yaw, span, there) < MostInOnePlace(type);
    }

    private int MostInOnePlace(FortificationType type)
    {
        BuildRules.SamePlace(OnePerPlace(type), KeepsPlacedHeight(type), maxSameTypeStack, stackCheckRadius, out int most, out _, out _);
        return most;
    }

    // Two of a kind. Fire steps run into each other at a bend.
    private bool InTheSamePlace(FortificationType type, Vector3 one, float yaw, Vector2 span, Vector3 other, float otherYaw, Vector2 otherSpan)
    {
        if (Stretches(type))
        {
            Bounds own = ShapeOf(type, span), its = ShapeOf(type, otherSpan);
            Vector3 middle = one + Quaternion.Euler(0f, yaw, 0f) * own.center, there = other + Quaternion.Euler(0f, otherYaw, 0f) * its.center;
            return Mathf.Abs(middle.y - there.y) < 1.2f && BuildRules.Overlap(middle.x, middle.z, own.extents.x, own.extents.z, yaw,
                there.x, there.z, its.extents.x, its.extents.z, otherYaw, BuildRules.RoofGive(yaw - otherYaw));
        }

        BuildRules.SamePlace(OnePerPlace(type), KeepsPlacedHeight(type), maxSameTypeStack, stackCheckRadius, out _, out float radius, out float height);
        float distance = HorizontalDistance(one, other);

        return Mathf.Abs(one.y - other.y) <= height
            && (type == FortificationType.FireStep ? BuildRules.SameStep(distance, yaw - otherYaw) : distance <= radius);
    }

    // Any of it: a sheet's corner may be behind the one it is put beside.
    private static bool InSight(FortificationType type, Vector3 stands, float yaw, Vector2 span, Vector3 eye)
    {
        Bounds shape = ShapeOf(type, span);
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
    private bool IsOnASpawn(FortificationType type, Vector3 stands, float yaw, Vector2 span)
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

        Bounds shape = ShapeOf(type, span);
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
        if (record.inFlight || KeepsPlacedHeight(record.type) || LockedToDigLimit(record.type) || NeverSettles(record.terrainOffset))
        {
            return record.position;
        }

        if (!record.settledKnown)
        {
            record.settled = record.position;
            record.settledKnown = true;

            if (FortificationStructure.TryGetTerrainSurfaceY(record.type, record.span, record.position, record.yaw, out float surfaceY))
            {
                record.settled.y = surfaceY + record.terrainOffset;
            }
        }

        return record.settled;
    }

    // From a point to the nearest bit of it.
    private static float DistanceTo(StructureRecord record, Vector3 point)
    {
        return DistanceTo(record.type, Settled(record), record.yaw, record.span, point);
    }

    private static float DistanceTo(FortificationType type, Vector3 stands, float yaw, Vector2 span, Vector3 point)
    {
        Vector3 at = Quaternion.Euler(0f, -yaw, 0f) * (point - stands);
        Bounds shape = ShapeOf(type, span);
        return BuildRules.DistanceToBox(at.x, at.y, at.z, shape.min.x, shape.min.y, shape.min.z, shape.max.x, shape.max.y, shape.max.z);
    }

    // How far a placement sits above the terrain under its footprint. Uses
    // the same sampling the structure settles with, so a freshly placed
    // structure does not immediately shift.
    private static float HeightAboveTerrain(FortificationType type, Vector3 position, float yaw, Vector2 span = default)
    {
        // Half a wall on a slope is as deep in the ground as the whole was there.
        return FortificationStructure.TryGetTerrainSurfaceY(type, span, position, yaw, out float surfaceY)
            ? Mathf.Max(IsHalf(type, span) ? -1.5f : 0f, position.y - surfaceY)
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
                    floor = Mathf.Max(floor, Settled(down).y + ShapeOf(down.type, down.span).max.y);
                }
            }

            moving.Remove(piece);

            if (floor >= at.y - 0.02f)
            {
                continue;
            }

            piece.position = new Vector3(at.x, floor, at.z);
            piece.terrainOffset = HeightAboveTerrain(piece.type, piece.position, piece.yaw, piece.span);
            piece.settledKnown = false;
            BroadcastFooting(piece.id, piece.terrainOffset);
        }
    }

    // Its foot on the other's top, more or less.
    private static bool StandsOn(StructureRecord above, StructureRecord under)
    {
        float top = Settled(under).y + ShapeOf(under.type, under.span).max.y;
        return Mathf.Abs(Settled(above).y - top) < 0.35f && StandsOver(above, under);
    }

    private static bool StandsOver(StructureRecord above, StructureRecord under)
    {
        Vector3 at = Settled(above);
        at.y = Settled(under).y + ShapeOf(under.type, under.span).center.y;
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
