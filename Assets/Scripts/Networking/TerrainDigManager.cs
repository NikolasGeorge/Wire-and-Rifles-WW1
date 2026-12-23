using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// Server-authoritative shallow digging on the scene's Unity Terrain.
//
// Design rules (from the digging notes):
// - Shallow only: dig depth is capped ~3 feet (0.9m) below the ORIGINAL
//   surface. Unity heightmaps cannot overhang, so tunnels are impossible.
// - Digging is blocked near placed structures, so wire and sandbags cannot
//   be undermined.
// - Every class can dig; Engineer moves buildDigMultiplier times as much.
// - Fill (Shift) restores ground back toward the original height, never
//   above it — no player-made mounds.
//
// Replication: the server validates each scoop and broadcasts it; clients
// apply scoops deterministically to their local terrain. Late joiners get
// the full scoop history. Digging runs on a runtime copy of the TerrainData,
// so the editor's TerrainData asset is never modified by play sessions —
// even if the editor crashes mid-session.
public class TerrainDigManager : NetworkBehaviour
{
    public static TerrainDigManager Instance { get; private set; }

    // Raised wherever a dig or crater is applied to this machine's terrain
    // (clients, and a server with no local client): the point and the
    // radius it reached. Map dressing that stands on the ground
    // (GroundSettle) follows it down.
    public static event System.Action<Vector3, float> Dug;
    public static event System.Action GroundReset;

    [Header("Dig Shape")]
    [Tooltip("Meters below the original surface a player can dig. ~3 feet.")]
    public float maxDigDepth = 0.9f;
    public float digRadius = 1.5f;
    [Tooltip("Meters of depth moved per scoop at the dig center, before the tool's share of it (DigRules.ScoopStrength) and the class's dig speed.")]
    public float depthPerScoop = 0.1f;
    [Tooltip("Shovel scoops dig to one level floor (maxDigDepth below the lowest ground the scoop covers). On a " +
        "slope the uphill side may go this much deeper than maxDigDepth to keep the floor level; past that it steps.")]
    public float levelFloorSlopeAllowance = 0.6f;

    [Header("Dig Rules")]
    public float maxDigDistance = 4f;
    [Tooltip("Seconds between scoops, the same for every class (a faster digger moves more per scoop).")]
    public float scoopInterval = 1f;

    private struct DigOp
    {
        public Vector3 point;
        public bool fill;
        public float radiusScale;
        public float scoopMultiplier;
    }

    private readonly List<DigOp> serverOps = new List<DigOp>();
    private readonly Dictionary<int, float> serverNextScoopTime = new Dictionary<int, float>();

    // Local terrain state. terrainData is a runtime clone owned by this
    // manager, never the project asset.
    private Terrain terrain;
    private TerrainData terrainData;
    private float[,] originalHeights;
    // Samples dug since the last reset (x, z, inclusive): a reset puts back
    // only these, not the whole 2049 x 2049 heightmap.
    private RectInt dugSamples;
    private bool anyDug;

    // Ops that arrived before the terrain finished initializing (Fish-Net
    // delivers the late-join sync RPCs before Start runs). Replayed once
    // ready — without this, joining clients silently dropped existing digs.
    private readonly List<(Vector3 point, bool fill, float radiusScale, float scoopMultiplier)> pendingOps =
        new List<(Vector3, bool, float, float)>();

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        InitializeTerrain();

        // Replay any ops that arrived before the terrain was ready.
        if (originalHeights != null && pendingOps.Count > 0)
        {
            foreach ((Vector3 point, bool fill, float radiusScale, float scoopMultiplier) op in pendingOps)
            {
                ApplyDigLocal(op.point, op.fill, op.radiusScale, op.scoopMultiplier);
            }

            pendingOps.Clear();
        }
    }

    // Snapshot the terrain and, if it sits at height zero (a flat default
    // terrain), raise every sample by maxDigDepth while lowering the
    // transform by the same amount. The surface stays exactly where it was,
    // but the heightmap now has headroom to dig DOWN into.
    private void InitializeTerrain()
    {
        terrain = Terrain.activeTerrain;

        if (terrain == null)
        {
            Debug.LogWarning("[Digging] No Terrain in scene — digging disabled.");
            return;
        }

        // Work on a copy: SetHeights on the scene's TerrainData writes straight
        // into the project asset in the editor. The collider must point at the
        // same copy or players would walk on the undug surface.
        terrainData = Instantiate(terrain.terrainData);
        terrain.terrainData = terrainData;

        TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();

        if (terrainCollider != null)
        {
            terrainCollider.terrainData = terrainData;
        }

        int resolution = terrainData.heightmapResolution;
        originalHeights = terrainData.GetHeights(0, 0, resolution, resolution);

        float sampleSpacing = terrainData.size.x / (resolution - 1);

        if (sampleSpacing > 1f)
        {
            Debug.LogWarning("[Digging] Terrain heightmap spacing is " + sampleSpacing.ToString("0.0")
                + "m per sample — dug holes will look chunky. Reduce Terrain Width/Length or raise"
                + " Heightmap Resolution for finer digging.");
        }

        // Level floors may dig up to levelFloorSlopeAllowance past maxDigDepth.
        float deepest = maxDigDepth + Mathf.Max(0f, levelFloorSlopeAllowance);
        float normalizedDepth = deepest / terrainData.size.y;
        float minHeight = float.MaxValue;

        foreach (float height in originalHeights)
        {
            minHeight = Mathf.Min(minHeight, height);
        }

        if (minHeight < normalizedDepth)
        {
            float[,] raised = (float[,])originalHeights.Clone();

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    raised[y, x] = Mathf.Min(1f, raised[y, x] + normalizedDepth);
                }
            }

            terrainData.SetHeights(0, 0, raised);
            terrain.transform.position += Vector3.down * deepest;
            originalHeights = raised;
        }
    }

    private void OnDestroy()
    {
        // The clone is a runtime object; the scene's Terrain reverts to its
        // asset reference when Play Mode ends.
        if (terrainData != null)
        {
            Destroy(terrainData);
            terrainData = null;
        }

        originalHeights = null;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public bool DiggingAvailable => terrain != null;

    // The next game, hosted or joined, starts on ground nobody has dug.
    public override void OnStartServer()
    {
        base.OnStartServer();
        serverOps.Clear();
        serverNextScoopTime.Clear();
        ResetTerrainLocal();
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        serverOps.Clear();
        ResetTerrainLocal();
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        ResetTerrainLocal();
    }

    // Digging next to player-made structures is allowed: structures settle
    // into whatever ground ends up beneath them (see
    // FortificationStructure's terrain adaptation), so undermining one just
    // lowers it rather than leaving it floating.

    // ---- Server ----

    [ServerRpc(RequireOwnership = false)]
    public void RequestDig(Vector3 point, bool fill, NetworkConnection sender = null)
    {
        if (sender == null || sender.FirstObject == null)
        {
            return;
        }

        PlayerNetworkSetup setup = sender.FirstObject.GetComponent<PlayerNetworkSetup>();
        PlayerNetworkHealth health = sender.FirstObject.GetComponent<PlayerNetworkHealth>();

        if (setup == null || (health != null && health.State != PlayerLifeState.Alive))
        {
            return;
        }

        // NaN passes the distance check below and would then throw inside
        // every client's (and every late joiner's) heightmap update.
        if (!ServerValidation.IsFinite(point))
        {
            return;
        }

        if (Vector3.Distance(sender.FirstObject.transform.position, point) > maxDigDistance + 2f)
        {
            return;
        }

        // Rate limit per player.
        if (serverNextScoopTime.TryGetValue(sender.ClientId, out float nextAllowed) && Time.time < nextAllowed)
        {
            return;
        }

        serverNextScoopTime[sender.ClientId] = Time.time + scoopInterval * 0.9f;

        // The tool he spawned with, not what the client says.
        float strength = DigRules.ScoopStrength(setup.AssignedDigTool, fill)
            * Mathf.Max(0.1f, PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier);

        serverOps.Add(new DigOp { point = point, fill = fill, radiusScale = 1f, scoopMultiplier = strength });
        ObserversApplyDig(point, fill, 1f, strength);
        ServerApplyWithoutLocalClient(point, fill, 1f, strength);
    }

    // Server-only: explosion crater — one big wide scoop. Only craters when
    // the blast is near the terrain surface. Scaled from digRadius (2.2 m in
    // the Test Area), so a crater reaches about 2.6 m from the blast.
    public void ServerAddCrater(Vector3 point, float radiusScale = 1.2f, float scoopMultiplier = 5f)
    {
        if (!IsServerStarted || terrain == null)
        {
            return;
        }

        float surfaceHeight = terrain.SampleHeight(point) + terrain.transform.position.y;

        if (Mathf.Abs(point.y - surfaceHeight) > 2f)
        {
            return;
        }

        serverOps.Add(new DigOp { point = point, fill = false, radiusScale = radiusScale, scoopMultiplier = scoopMultiplier });
        ObserversApplyDig(point, false, radiusScale, scoopMultiplier);
        ServerApplyWithoutLocalClient(point, false, radiusScale, scoopMultiplier);
    }

    public override void OnSpawnServer(NetworkConnection connection)
    {
        base.OnSpawnServer(connection);

        if (serverOps.Count == 0)
        {
            return;
        }

        // Replay dig history for late joiners in batches.
        const int batchSize = 200;

        for (int start = 0; start < serverOps.Count; start += batchSize)
        {
            int count = Mathf.Min(batchSize, serverOps.Count - start);
            Vector3[] points = new Vector3[count];
            bool[] fills = new bool[count];
            float[] radiusScales = new float[count];
            float[] scoopMultipliers = new float[count];

            for (int i = 0; i < count; i++)
            {
                points[i] = serverOps[start + i].point;
                fills[i] = serverOps[start + i].fill;
                radiusScales[i] = serverOps[start + i].radiusScale;
                scoopMultipliers[i] = serverOps[start + i].scoopMultiplier;
            }

            TargetSyncDigOps(connection, points, fills, radiusScales, scoopMultipliers);
        }
    }

    // A new round: the ground goes back to how the map started, and late
    // joiners stop replaying the previous round's digging.
    public void ServerResetForNewMatch()
    {
        if (!IsServerInitialized)
        {
            return;
        }

        serverOps.Clear();
        serverNextScoopTime.Clear();
        ObserversResetTerrain();

        if (!IsClientInitialized)
        {
            ResetTerrainLocal();
        }
    }

    // Observers RPCs only run on clients. A host's client applies the dig
    // for the server too (same scene), but a dedicated server has no client,
    // so without this its terrain never changed: bullets and line-of-sight
    // checks hit ground that every player had already dug away.
    private void ServerApplyWithoutLocalClient(Vector3 point, bool fill, float radiusScale, float scoopMultiplier)
    {
        if (!IsClientInitialized)
        {
            ApplyDigLocal(point, fill, radiusScale, scoopMultiplier);
        }
    }

    // ---- Client application ----

    [ObserversRpc]
    private void ObserversResetTerrain()
    {
        ResetTerrainLocal();
    }

    private void ResetTerrainLocal()
    {
        // Ops held for a terrain that was not ready yet belong to the old
        // round; drop them so they are not replayed onto the fresh ground.
        pendingOps.Clear();

        if (terrainData != null && originalHeights != null)
        {
            if (anyDug)
            {
                float[,] patch = new float[dugSamples.height, dugSamples.width];

                for (int z = 0; z < dugSamples.height; z++)
                {
                    for (int x = 0; x < dugSamples.width; x++)
                    {
                        patch[z, x] = originalHeights[dugSamples.y + z, dugSamples.x + x];
                    }
                }

                terrainData.SetHeights(dugSamples.x, dugSamples.y, patch);
                anyDug = false;
            }

            GroundReset?.Invoke();
        }
    }

    [ObserversRpc]
    private void ObserversApplyDig(Vector3 point, bool fill, float radiusScale, float scoopMultiplier)
    {
        ApplyDigLocal(point, fill, radiusScale, scoopMultiplier);
    }

    [TargetRpc]
    private void TargetSyncDigOps(NetworkConnection connection, Vector3[] points, bool[] fills,
        float[] radiusScales, float[] scoopMultipliers)
    {
        for (int i = 0; i < points.Length; i++)
        {
            ApplyDigLocal(points[i], fills[i], radiusScales[i], scoopMultipliers[i]);
        }
    }

    // The lowest anyone can ever dig the ground under a footprint (a line
    // halfLength either side of center, along the horizontal direction
    // along), in world y: where a trench wall's base goes. See
    // DigRules.TrenchWallBase. Ground within two dig radii counts, since a
    // scoop centred beside the wall can reach under it.
    public float DigLimitY(Vector3 center, Vector3 along, float halfLength, Terrain onTerrain = null)
    {
        Terrain activeTerrain = onTerrain != null ? onTerrain : terrain != null ? terrain : Terrain.activeTerrain;

        if (activeTerrain == null || !ServerValidation.IsFinite(center))
        {
            return center.y - maxDigDepth;
        }

        TerrainData data = activeTerrain.terrainData;
        Vector3 size = data.size;
        Vector3 origin = activeTerrain.transform.position;
        int resolution = data.heightmapResolution;
        float spacingX = size.x / (resolution - 1);
        float spacingZ = size.z / (resolution - 1);
        along.y = 0f;
        along = along.sqrMagnitude > 0.0001f ? along.normalized : Vector3.right;

        // Before the round's copy is taken (or with no manager running) the
        // terrain as it is stands in for the original.
        float OriginalAt(int sampleX, int sampleZ)
        {
            sampleX = Mathf.Clamp(sampleX, 0, resolution - 1);
            sampleZ = Mathf.Clamp(sampleZ, 0, resolution - 1);
            return originalHeights != null && activeTerrain == terrain
                ? originalHeights[sampleZ, sampleX] * size.y
                : data.GetHeight(sampleX, sampleZ);
        }

        float footprintLowest = float.MaxValue;

        for (float t = -halfLength; t <= halfLength + 0.001f; t += 0.5f)
        {
            Vector3 local = center + along * t - origin;
            footprintLowest = Mathf.Min(footprintLowest,
                OriginalAt(Mathf.RoundToInt(local.x / spacingX), Mathf.RoundToInt(local.z / spacingZ)));
        }

        float reach = digRadius * 2f;
        Vector3 a = center - along * halfLength - origin;
        Vector3 b = center + along * halfLength - origin;
        int minX = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / spacingX);
        int maxX = Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / spacingX);
        int minZ = Mathf.FloorToInt((Mathf.Min(a.z, b.z) - reach) / spacingZ);
        int maxZ = Mathf.CeilToInt((Mathf.Max(a.z, b.z) + reach) / spacingZ);
        float nearbyLowest = footprintLowest;
        Vector2 segA = new Vector2(a.x, a.z), segB = new Vector2(b.x, b.z), seg = segB - segA;

        for (int sz = minZ; sz <= maxZ; sz++)
        {
            for (int sx = minX; sx <= maxX; sx++)
            {
                Vector2 p = new Vector2(sx * spacingX, sz * spacingZ);
                float t = seg.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - segA, seg) / seg.sqrMagnitude) : 0f;

                if (Vector2.Distance(p, segA + seg * t) <= reach)
                {
                    nearbyLowest = Mathf.Min(nearbyLowest, OriginalAt(sx, sz));
                }
            }
        }

        return origin.y + DigRules.TrenchWallBase(footprintLowest, nearbyLowest, maxDigDepth, Mathf.Max(0f, levelFloorSlopeAllowance));
    }

    // Lower (or raise) a circular patch of terrain around the point. Never
    // above the original surface; how deep it may go is DigRules.LowestHeight.
    private void ApplyDigLocal(Vector3 point, bool fill, float radiusScale, float scoopMultiplier)
    {
        if (originalHeights == null)
        {
            // Terrain not initialized yet — hold the op and replay it later.
            pendingOps.Add((point, fill, radiusScale, scoopMultiplier));
            return;
        }

        // Defensive: a bad op must never throw, because ops are replayed in
        // batches and one exception would skip the rest of the batch.
        if (terrain == null || !ServerValidation.IsFinite(point)
            || !ServerValidation.IsFinite(radiusScale) || !ServerValidation.IsFinite(scoopMultiplier))
        {
            return;
        }

        float effectiveRadius = digRadius * Mathf.Max(0.1f, radiusScale);

        int resolution = terrainData.heightmapResolution;
        Vector3 terrainPosition = terrain.transform.position;
        Vector3 size = terrainData.size;

        float normalizedX = (point.x - terrainPosition.x) / size.x;
        float normalizedZ = (point.z - terrainPosition.z) / size.z;

        if (normalizedX < 0f || normalizedX > 1f || normalizedZ < 0f || normalizedZ > 1f)
        {
            return;
        }

        int centerX = Mathf.RoundToInt(normalizedX * (resolution - 1));
        int centerZ = Mathf.RoundToInt(normalizedZ * (resolution - 1));

        int radiusSamples = Mathf.Max(1, Mathf.CeilToInt(effectiveRadius / (size.x / (resolution - 1))));

        int minX = Mathf.Clamp(centerX - radiusSamples, 0, resolution - 1);
        int maxX = Mathf.Clamp(centerX + radiusSamples, 0, resolution - 1);
        int minZ = Mathf.Clamp(centerZ - radiusSamples, 0, resolution - 1);
        int maxZ = Mathf.Clamp(centerZ + radiusSamples, 0, resolution - 1);

        int width = maxX - minX + 1;
        int height = maxZ - minZ + 1;

        // GetHeights/SetHeights are (row, column) = (z, x).
        float[,] patch = terrainData.GetHeights(minX, minZ, width, height);

        float normalizedScoop = depthPerScoop * Mathf.Max(0.1f, scoopMultiplier) / size.y;
        float normalizedDepth = maxDigDepth / size.y;
        float normalizedAllowance = levelFloorSlopeAllowance / size.y;
        float sampleSpacing = size.x / (resolution - 1);

        // Scoops by hand (the 1x wide ops from RequestDig, whatever the tool)
        // have a flat bottom and dig to one level floor; explosion craters
        // (wider) keep their bowl and dig a fixed depth below each spot
        // (DigRules).
        bool shovel = Mathf.Approximately(radiusScale, 1f);
        float scoopLowestOriginal = float.MaxValue;

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                int sampleX = minX + x;
                int sampleZ = minZ + z;
                float worldDistance = new Vector2((sampleX - centerX) * sampleSpacing,
                    (sampleZ - centerZ) * sampleSpacing).magnitude;

                if (worldDistance <= effectiveRadius)
                {
                    scoopLowestOriginal = Mathf.Min(scoopLowestOriginal, originalHeights[sampleZ, sampleX]);
                }
            }
        }

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                int sampleX = minX + x;
                int sampleZ = minZ + z;

                float worldDistance = new Vector2((sampleX - centerX) * sampleSpacing,
                    (sampleZ - centerZ) * sampleSpacing).magnitude;

                if (worldDistance > effectiveRadius)
                {
                    continue;
                }

                float falloff = DigRules.Falloff(worldDistance / effectiveRadius, shovel);
                float original = originalHeights[sampleZ, sampleX];
                float lowest = DigRules.LowestHeight(original, scoopLowestOriginal, normalizedDepth, normalizedAllowance, shovel && !fill);

                patch[z, x] = DigRules.AfterScoop(patch[z, x], original, lowest, normalizedScoop * falloff, fill);
            }
        }

        terrainData.SetHeights(minX, minZ, patch);
        RectInt touched = new RectInt(minX, minZ, width, height);

        if (anyDug)
        {
            int left = Mathf.Min(dugSamples.xMin, touched.xMin);
            int bottom = Mathf.Min(dugSamples.yMin, touched.yMin);
            dugSamples = new RectInt(left, bottom, Mathf.Max(dugSamples.xMax, touched.xMax) - left, Mathf.Max(dugSamples.yMax, touched.yMax) - bottom);
        }
        else
        {
            dugSamples = touched;
            anyDug = true;
        }
        Dug?.Invoke(point, effectiveRadius);
    }
}
