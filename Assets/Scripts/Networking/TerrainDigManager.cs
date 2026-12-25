using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// Server-authoritative digging on the scene's Unity Terrain.
//
// Design rules (from the digging notes):
// - Down to 1.4 m below the ORIGINAL surface, a trench of the map's to 2 m below
//   the country round it, 1 m by a building (DigLimits, DigRules).
//   Unity heightmaps cannot overhang, so tunnels are impossible.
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
    [Tooltip("How deep each spot may be dug (made by the map builder). Without it: Max Dig Depth everywhere.")]
    public DigLimits limits;
    [Tooltip("Meters below the original surface a player can dig on a map without Limits.")]
    public float maxDigDepth = 1.4f;
    public float digRadius = 1.5f;
    [Tooltip("Meters of depth moved per scoop at the dig center, before the tool's share of it (DigRules.ScoopStrength) and the class's dig speed.")]
    public float depthPerScoop = 0.1f;
    [Tooltip("Shovel scoops dig to one level floor (as deep as the lowest ground the scoop covers may be dug). On a " +
        "slope the uphill side may go this much deeper than its own limit to keep the floor level; past that it steps.")]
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
        public Vector3[] walls;     // the trench walls near it (x, z, yaw), or null; by hand, and thrown up, turned so that they look at their earth
    }

    // More than this near one crater, and the rest are left out.
    private const int MostWalls = 14;

    // An op this wide is no hole: earth is thrown up behind the first of its walls.
    private const float ThrownUp = -1f;
    private const float ThrownUpReach = 4.2f;   // metres round the wall's middle
    private const float ThrownUpDeep = 2f;      // and behind its boards

    private readonly List<DigOp> serverOps = new List<DigOp>();
    private readonly Dictionary<int, float> serverNextScoopTime = new Dictionary<int, float>();

    // Local terrain state. terrainData is a runtime clone owned by this
    // manager, never the project asset.
    private Terrain terrain;
    private TerrainData terrainData;
    private float[,] originalHeights;
    // The same as it has been dug, with all its edges; the terrain shows it rounded
    // off (Soften).
    private float[,] dugHeights;
    // Samples dug since the last reset (x, z, inclusive): a reset puts back
    // only these, not the whole 2049 x 2049 heightmap.
    private RectInt dugSamples;
    private bool anyDug;

    // Ops that arrived before the terrain finished initializing (Fish-Net
    // delivers the late-join sync RPCs before Start runs). Replayed once
    // ready — without this, joining clients silently dropped existing digs.
    private readonly List<DigOp> pendingOps = new List<DigOp>();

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
            DigOp[] waiting = pendingOps.ToArray();
            pendingOps.Clear();
            ApplyOps(waiting);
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

        dugHeights = (float[,])originalHeights.Clone();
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
        dugHeights = null;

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
            * Mathf.Max(0.1f, PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier) * EliteRules.WorkSpeed(setup.EliteStats);

        DigOp op = ByHand(point, fill, strength);

        // Nothing to move there: not worth telling anyone, nor whoever joins later.
        if (!Moves(op))
        {
            return;
        }

        ServerDo(op);
    }

    // The earth behind a trench wall stays: it is held up by it.
    private DigOp ByHand(Vector3 point, bool fill, float strength)
    {
        return new DigOp
        {
            point = point, fill = fill, radiusScale = 1f, scoopMultiplier = strength,
            walls = FortificationManager.WallsWithEarth(point, digRadius * DigRules.HandWider + DigRules.BankReach * 2f + 1f, MostWalls)
        };
    }

    // ---- The dugout ----

    // Its front and stairs cut into the ground, with a way down to it where there is no
    // trench. point: the sill of its door; scoopMultiplier: its yaw; fill: it has a way down of its own.
    private const float DugOut = -2f;

    // And fallen in: a hole one can walk out of.
    private const float FallenIn = -3f;
    private const float DugoutReach = 6.5f;     // metres round its door

    // Its front and stairs, and the room under the ground behind them.
    private static readonly Vector2[] frontSpots =
    {
        new Vector2(-1.5f, 0.7f), new Vector2(0f, 0.7f), new Vector2(1.5f, 0.7f), new Vector2(-1.5f, 1.8f), new Vector2(0f, 1.8f), new Vector2(1.5f, 1.8f)
    };

    private static readonly Vector2[] roomSpots =
    {
        new Vector2(-1.8f, 2.8f), new Vector2(0f, 2.8f), new Vector2(1.8f, 2.8f), new Vector2(-1.8f, 4.4f), new Vector2(0f, 4.4f), new Vector2(1.8f, 4.4f),
        new Vector2(-1.8f, 6f), new Vector2(0f, 6f), new Vector2(1.8f, 6f)
    };

    // Under the sides of the earth heaped over the stairs: a hollow there would be filled.
    private static readonly Vector2[] besideSpots = { new Vector2(-3f, 0.9f), new Vector2(3f, 0.9f), new Vector2(-3f, 2.4f), new Vector2(3f, 2.4f) };

    // How deep one would stand with its door there. ground: the height it is dug into;
    // before: of what lies in front of its door. False: there is not enough earth to dig
    // it into, or it is too uneven.
    public bool TryPlanDugout(Vector3 door, float yaw, out float floor, out bool ramp, out float ground, out float before)
    {
        floor = ground = before = door.y;
        ramp = false;

        if (originalHeights == null || !ServerValidation.IsFinite(door))
        {
            return false;
        }

        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float low = float.MaxValue, high = float.MinValue, least = float.MaxValue, deepest = float.MinValue;
        ground = 0f;

        float Feel(Vector2 spot)
        {
            Vector3 at = door + turn * new Vector3(spot.x, 0f, spot.y);
            return terrain.SampleHeight(at) + terrain.transform.position.y;
        }

        foreach (Vector2 spot in frontSpots)
        {
            float height = Feel(spot);
            Vector3 at = door + turn * new Vector3(spot.x, 0f, spot.y);
            float allowed = AllowedAt(at.x, at.z);
            least = Mathf.Min(least, allowed);
            deepest = Mathf.Max(deepest, height + DroppedAt(at.x, at.z) - allowed);
            low = Mathf.Min(low, height);
            high = Mathf.Max(high, height);
            ground += height / frontSpots.Length;
        }

        before = (Feel(new Vector2(-0.4f, -1.1f)) + Feel(new Vector2(0.4f, -1.1f))) * 0.5f;

        // Into the side of a trench: that may be dug away wherever a trench may be, but
        // not onto a slope. On open ground it goes by what may be dug there.
        if (high - low > 1.1f || (DugoutRules.IsBank(ground, before) ? !DugoutRules.EvenBefore(before, Feel(new Vector2(0f, -1.9f))) : least < 0.5f)
            || !DugoutRules.TryFloor(ground, before, ground - deepest, out floor, out ramp))
        {
            return false;
        }

        foreach (Vector2 spot in roomSpots)
        {
            if (Feel(spot) < floor + DugoutRules.EarthOver)
            {
                return false;
            }
        }

        // The way down to it has to go all the way, what is right before the door be made
        // even, and no drop be near.
        for (float along = 0.5f; along < (ramp ? DugoutRules.RampLong(before, floor) + 0.6f : 2.8f); along += 0.4f)
        {
            Vector3 at = door + turn * new Vector3(0f, 0f, -along);
            float height = Feel(new Vector2(0f, -along)), lowest = height + DroppedAt(at.x, at.z) - AllowedAt(at.x, at.z);

            float wanted = Mathf.Min(height, floor + Mathf.Max(0f, along - DugoutRules.RampFlat) * DugoutRules.RampSlope);

            if ((ramp || along < DugoutRules.ApronLong) && wanted < lowest - (ramp && along < 1.4f ? 0.03f : 0.12f) || height < floor - DugoutRules.DropBefore)
            {
                return false;
            }
        }

        foreach (Vector2 spot in besideSpots)
        {
            if (Feel(spot) < ground - 1f)
            {
                return false;
            }
        }

        return true;
    }

    // Server-only: it is finished.
    public void ServerDigDugout(Vector3 door, float yaw)
    {
        if (IsServerStarted && terrain != null)
        {
            // As the ground is by now: somebody may have dug before it meanwhile.
            TryPlanDugout(door, yaw, out _, out _, out float ground, out float before);
            bool way = before > door.y + 0.05f;

            // A hump before it goes too, but not the far side of a trench.
            for (float along = 0.6f; !DugoutRules.IsBank(ground, before) && along < 2.4f; along += 0.5f)
            {
                Vector3 at = door + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -along);
                way |= terrain.SampleHeight(at) + terrain.transform.position.y > door.y + 0.05f;
            }

            ServerDo(new DigOp { point = door, fill = way, radiusScale = DugOut, scoopMultiplier = yaw, walls = new[] { FortificationManager.DugoutWall(door, yaw) } });
        }
    }

    // Server-only: it is gone, and nobody is in it.
    public void ServerFallIn(Vector3 door, float yaw)
    {
        if (IsServerStarted && terrain != null)
        {
            var op = new DigOp { point = door, radiusScale = FallenIn, scoopMultiplier = yaw };
            op.walls = FortificationManager.Instance != null ? FortificationManager.Instance.ServerTrenchWallsNear(door, DugoutReach, MostWalls) : null;
            ServerDo(op);
        }
    }

    private void DigDugout(DigOp op, RectInt area, float[,] patch)
    {
        Vector3 origin = terrain.transform.position;
        float tall = terrainData.size.y, spacing = terrainData.size.x / (terrainData.heightmapResolution - 1);
        float cos = Mathf.Cos(op.scoopMultiplier * Mathf.Deg2Rad), sin = Mathf.Sin(op.scoopMultiplier * Mathf.Deg2Rad), floor = op.point.y - origin.y;

        for (int k = 0; k < area.height; k++)
        {
            for (int i = 0; i < area.width; i++)
            {
                float x = origin.x + (area.x + i) * spacing, z = origin.z + (area.y + k) * spacing, dx = x - op.point.x, dz = z - op.point.z;
                float across = dx * cos - dz * sin, inward = dx * sin + dz * cos, now = patch[k, i] * tall;
                float to = op.radiusScale == DugOut ? DugoutRules.Dug(across, inward, floor, op.fill, now) : DugoutRules.Ruin(across, inward, floor, now), original = originalHeights[area.y + k, area.x + i] * tall;

                // The way down keeps to what may be dug; what is left of it does not take
                // the ground from under a wall that stands beside it.
                if (op.radiusScale == DugOut && inward < -0.35f)
                {
                    to = Mathf.Max(to, Mathf.Min(now, original - AllowedAt(x, z)));
                }
                else if (op.radiusScale == FallenIn && FromWalls(op.walls, x, z) < 0.5f)
                {
                    to = Mathf.Max(to, now);
                }

                patch[k, i] = to / tall;
            }
        }
    }

    // Nobody moves any earth over a dugout that stands, and none from beside it steeper
    // than a man can walk. before: as it was, both of that area.
    private void HoldDugouts(Vector3[] walls, RectInt area, float[,] before, float[,] after, float[,] patch, Vector2Int corner)
    {
        Vector3 origin = terrain.transform.position;
        float tall = terrainData.size.y, spacing = terrainData.size.x / (terrainData.heightmapResolution - 1);

        foreach (Vector3 wall in walls)
        {
            if (!FortificationManager.IsDugoutMark(wall))
            {
                continue;
            }

            Quaternion turn = Quaternion.Euler(0f, wall.z, 0f);

            for (int k = 0; k < area.height; k++)
            {
                for (int i = 0; i < area.width; i++)
                {
                    float x = origin.x + (area.x + i) * spacing, z = origin.z + (area.y + k) * spacing;
                    FortificationManager.InDugoutAxes(wall, x, z, out float across, out float inward);
                    float off = DugoutRules.FromHeld(across, inward);

                    if (off <= 0f)
                    {
                        after[k, i] = before[k, i];
                    }
                    else if ((inward > 0f ? off : Mathf.Abs(across) - 1.2f) < 4f && inward > -5f && after[k, i] < before[k, i])
                    {
                        // Before the door the sill is what counts: nobody digs a ditch there.
                        if (inward <= 0f)
                        {
                            off = Mathf.Max(0f, Mathf.Abs(across) - 1f) + Mathf.Max(0f, -inward - 1.2f);
                            across = 0f;
                            inward = 0.4f;
                        }

                        // As high as the nearest of what is held, less the slope down from it.
                        Vector3 held = turn * new Vector3(Mathf.Clamp(across, -DugoutRules.HeldHalf, DugoutRules.HeldHalf), 0f, Mathf.Clamp(inward, 0f, DugoutRules.RoomTo + DugoutRules.PitWider));
                        int column = Mathf.RoundToInt((wall.x + held.x - origin.x) / spacing), row = Mathf.RoundToInt((wall.y + held.z - origin.z) / spacing);
                        int inX = column - corner.x, inZ = row - corner.y;
                        float there = inX >= 0 && inZ >= 0 && inX < patch.GetLength(1) && inZ < patch.GetLength(0) ? patch[inZ, inX]
                            : dugHeights[Mathf.Clamp(row, 0, dugHeights.GetLength(0) - 1), Mathf.Clamp(column, 0, dugHeights.GetLength(1) - 1)];
                        after[k, i] = Mathf.Max(after[k, i], Mathf.Min(before[k, i], there - off * DigRules.WalkSlope / tall));
                    }
                }
            }
        }
    }

    // Shown as sharp as it was dug: over it, and level before its door.
    private static bool IsExact(Vector3[] walls, float x, float z)
    {
        for (int i = 0; walls != null && i < walls.Length; i++)
        {
            if (FortificationManager.IsDugoutMark(walls[i]))
            {
                FortificationManager.InDugoutAxes(walls[i], x, z, out float across, out float inward);
                if (DugoutRules.FromHeld(across, inward) <= 0f || inward < 0f && inward > -1.7f && Mathf.Abs(across) < 1.6f) return true;
            }
        }

        return false;
    }

    // ---- Where stairs go down through the ground ----

    private readonly HashSet<Vector2Int> holes = new HashSet<Vector2Int>();

    // After the heights: a square of the ground between four of its spots is there or not.
    private void OpenAndShut(DigOp[] ops)
    {
        bool any = false;

        foreach (DigOp op in ops)
        {
            if (op.radiusScale > DugOut || !TryGetArea(op, out RectInt area))
            {
                continue;
            }

            Vector3 origin = terrain.transform.position;
            float tall = terrainData.size.y, spacing = terrainData.size.x / (terrainData.heightmapResolution - 1), sill = op.point.y - origin.y;
            float cos = Mathf.Cos(op.scoopMultiplier * Mathf.Deg2Rad), sin = Mathf.Sin(op.scoopMultiplier * Mathf.Deg2Rad);

            for (int k = area.yMin; k < area.yMax - 1; k++)
            {
                for (int i = area.xMin; i < area.xMax - 1; i++)
                {
                    bool open = false;

                    for (int part = 0; part < 36 && !open; part++)
                    {
                        float u = part % 6 / 5f, v = part / 6 / 5f, dx = origin.x + (i + u) * spacing - op.point.x, dz = origin.z + (k + v) * spacing - op.point.z;
                        float height = Mathf.Lerp(Mathf.Lerp(dugHeights[k, i], dugHeights[k, i + 1], u), Mathf.Lerp(dugHeights[k + 1, i], dugHeights[k + 1, i + 1], u), v) * tall;
                        open = DugoutRules.IsHole(dx * cos - dz * sin, dx * sin + dz * cos, height - sill);
                    }

                    if (open && op.radiusScale == DugOut)
                    {
                        any |= holes.Add(new Vector2Int(i, k));
                    }
                    else if (op.radiusScale == FallenIn)
                    {
                        // Every one near it that is its own.
                        float dx = origin.x + (i + 0.5f) * spacing - op.point.x, dz = origin.z + (k + 0.5f) * spacing - op.point.z;
                        if (DugoutRules.FromHeld(dx * cos - dz * sin, dx * sin + dz * cos) < 0.6f && holes.Remove(new Vector2Int(i, k))) any = Shut(i, k);
                    }
                }
            }
        }

        if (any)
        {
            foreach (Vector2Int hole in holes) terrainData.SetHoles(hole.x, hole.y, gone);
        }
    }

    private static readonly bool[,] gone = { { false } }, whole = { { true } };

    private bool Shut(int column, int row)
    {
        terrainData.SetHoles(column, row, whole);
        return true;
    }

    // For everyone, and for whoever joins later.
    private void ServerDo(DigOp op)
    {
        serverOps.Add(op);

        if (op.walls == null)
        {
            ObserversApplyDig(op.point, op.fill, op.radiusScale, op.scoopMultiplier);
        }
        else
        {
            ObserversApplyByWalls(op.point, op.fill, op.radiusScale, op.scoopMultiplier, op.walls);
        }

        // Observers RPCs only run on clients. A host's client applies it for the
        // server too (same scene), but a dedicated server has no client, so
        // without this its terrain never changed: bullets and line-of-sight
        // checks hit ground that every player had already dug away.
        if (!IsClientInitialized)
        {
            oneOp[0] = op;
            ApplyOps(oneOp);
        }
    }

    // Server-only: a trench wall is finished, and the gap behind it is filled up to
    // a slope against its boards, round its ends too.
    public void ServerThrowUpEarth(Vector3 foot, float yaw)
    {
        if (!IsServerStarted || terrain == null || !FortificationManager.TryTurnToEarth(foot, yaw, out Vector3 wall))
        {
            return;
        }

        var walls = new List<Vector3> { wall };

        foreach (Vector3 other in FortificationManager.WallsWithEarth(foot, ThrownUpReach + 1f, MostWalls) ?? new Vector3[0])
        {
            if ((new Vector2(other.x, other.y) - new Vector2(wall.x, wall.y)).sqrMagnitude > 0.01f)
            {
                walls.Add(other);
            }
        }

        var op = new DigOp { point = foot, radiusScale = ThrownUp, scoopMultiplier = 1f, walls = walls.ToArray() };

        if (Moves(op))
        {
            ServerDo(op);
        }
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

        // The walls go along with it: whoever joins later digs the same crater, even
        // if they are gone by then.
        var op = new DigOp { point = point, radiusScale = radiusScale, scoopMultiplier = scoopMultiplier };
        op.walls = FortificationManager.Instance != null
            ? FortificationManager.Instance.ServerTrenchWallsNear(point, RadiusOf(op) + DigRules.BankReach + 2f, MostWalls) : null;
        ServerDo(op);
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
            byte[] wallCounts = new byte[count];
            var walls = new List<Vector3>();

            for (int i = 0; i < count; i++)
            {
                if (serverOps[start + i].walls != null)
                {
                    wallCounts[i] = (byte)serverOps[start + i].walls.Length;
                    walls.AddRange(serverOps[start + i].walls);
                }

                points[i] = serverOps[start + i].point;
                fills[i] = serverOps[start + i].fill;
                radiusScales[i] = serverOps[start + i].radiusScale;
                scoopMultipliers[i] = serverOps[start + i].scoopMultiplier;
            }

            TargetSyncDigOps(connection, points, fills, radiusScales, scoopMultipliers, wallCounts, walls.ToArray());
        }
    }

    // A new match: the ground goes back to how the map started, and late
    // joiners stop replaying the old digging. keepWorks: the next round of the
    // same match is fought over the ground as the last one left it.
    public void ServerResetForNewMatch(bool keepWorks = false)
    {
        if (!IsServerInitialized)
        {
            return;
        }

        serverNextScoopTime.Clear();

        if (keepWorks)
        {
            return;
        }

        serverOps.Clear();
        ObserversResetTerrain();

        if (!IsClientInitialized)
        {
            ResetTerrainLocal();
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
                        patch[z, x] = dugHeights[dugSamples.y + z, dugSamples.x + x] = originalHeights[dugSamples.y + z, dugSamples.x + x];
                    }
                }

                terrainData.SetHeights(dugSamples.x, dugSamples.y, patch);
                anyDug = false;

                foreach (Vector2Int hole in holes) Shut(hole.x, hole.y);
                holes.Clear();
            }

            GroundReset?.Invoke();
        }
    }

    // By hand (1), not a shell's crater, a wall's earth or a dugout.
    private static void ShowEarth(Vector3 point, bool fill, float radiusScale, float scoopMultiplier)
    {
        if (radiusScale == 1f && scoopMultiplier > 0f)
        {
            EarthSpray.ShowTheirs(point, fill);
        }
    }

    [ObserversRpc]
    private void ObserversApplyDig(Vector3 point, bool fill, float radiusScale, float scoopMultiplier)
    {
        ShowEarth(point, fill, radiusScale, scoopMultiplier);
        oneOp[0] = new DigOp { point = point, fill = fill, radiusScale = radiusScale, scoopMultiplier = scoopMultiplier };
        ApplyOps(oneOp);
    }

    [ObserversRpc]
    private void ObserversApplyByWalls(Vector3 point, bool fill, float radiusScale, float scoopMultiplier, Vector3[] walls)
    {
        ShowEarth(point, fill, radiusScale, scoopMultiplier);
        oneOp[0] = new DigOp { point = point, fill = fill, radiusScale = radiusScale, scoopMultiplier = scoopMultiplier, walls = walls };
        ApplyOps(oneOp);
    }

    [TargetRpc]
    private void TargetSyncDigOps(NetworkConnection connection, Vector3[] points, bool[] fills,
        float[] radiusScales, float[] scoopMultipliers, byte[] wallCounts, Vector3[] walls)
    {
        var ops = new DigOp[points.Length];
        int taken = 0;

        for (int i = 0; i < points.Length; i++)
        {
            ops[i] = new DigOp { point = points[i], fill = fills[i], radiusScale = radiusScales[i], scoopMultiplier = scoopMultipliers[i] };

            if (wallCounts[i] > 0)
            {
                ops[i].walls = new Vector3[wallCounts[i]];
                System.Array.Copy(walls, taken, ops[i].walls, 0, wallCounts[i]);
                taken += wallCounts[i];
            }
        }

        ApplyOps(ops);
    }

    // How far below the surface the map gives it this spot may be dug, metres.
    public float AllowedAt(float x, float z)
    {
        // A map that has none worked out: the open depth, but not from under boards.
        return limits != null ? limits.At(x, z) : TrenchBoards.StandAt(x, z, 0.6f) ? 0f : maxDigDepth;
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

        // As far down as this sample may be dug.
        float LowestAt(int sampleX, int sampleZ, out float allowed)
        {
            allowed = AllowedAt(origin.x + sampleX * spacingX, origin.z + sampleZ * spacingZ);
            return OriginalAt(sampleX, sampleZ) - allowed;
        }

        float footprintLowest = float.MaxValue, most = 0f;

        for (float t = -halfLength; t <= halfLength + 0.001f; t += 0.5f)
        {
            Vector3 local = center + along * t - origin;
            int sampleX = Mathf.RoundToInt(local.x / spacingX), sampleZ = Mathf.RoundToInt(local.z / spacingZ);
            footprintLowest = Mathf.Min(footprintLowest, LowestAt(sampleX, sampleZ, out float allowed));
            most = Mathf.Max(most, allowed);
        }

        float reach = digRadius * DigRules.HandWider * 2f;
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
                    nearbyLowest = Mathf.Min(nearbyLowest, LowestAt(sx, sz, out _));
                }
            }
        }

        return origin.y + DigRules.TrenchWallBase(footprintLowest, nearbyLowest, levelFloorSlopeAllowance * DigRules.AllowanceShare(most));
    }

    // How much lower the ground is here than the map made it, metres.
    public float DroppedAt(float x, float z)
    {
        if (originalHeights == null || !anyDug)
        {
            return 0f;
        }

        int last = terrainData.heightmapResolution - 1;
        Vector3 origin = terrain.transform.position, size = terrainData.size;
        float u = Mathf.Clamp((x - origin.x) / size.x, 0f, 1f) * last, v = Mathf.Clamp((z - origin.z) / size.z, 0f, 1f) * last;
        int i = Mathf.Min((int)u, last - 1), k = Mathf.Min((int)v, last - 1);
        float before = Mathf.Lerp(Mathf.Lerp(originalHeights[k, i], originalHeights[k, i + 1], u - i),
            Mathf.Lerp(originalHeights[k + 1, i], originalHeights[k + 1, i + 1], u - i), v - k);
        return Mathf.Max(0f, before * size.y - terrainData.GetInterpolatedHeight(u / last, v / last));
    }

    private readonly DigOp[] oneOp = new DigOp[1];

    // Lower (or raise) circular patches of terrain. Never above the original
    // surface; how deep it may go is DigRules.LowestHeight. Any number at once: a man who joins late gets a match's worth of digging,
    // and the terrain is written to only once for each batch of it.
    private void ApplyOps(DigOp[] ops)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("digging");
        if (originalHeights == null)
        {
            // Terrain not initialized yet — hold the ops and replay them later.
            pendingOps.AddRange(ops);
            return;
        }

        RectInt area = default;
        bool any = false;

        foreach (DigOp op in ops)
        {
            if (TryGetArea(op, out RectInt touched))
            {
                area = any ? Around(area, touched) : touched;
                any = true;
            }
        }

        if (!any)
        {
            return;
        }

        // Heights are (row, column) = (z, x).
        float[,] patch = Copy(dugHeights, area);

        foreach (DigOp op in ops)
        {
            if (TryGetArea(op, out RectInt touched))
            {
                Scoop(op, touched, patch, area.position, true);
            }
        }

        for (int k = 0; k < area.height; k++)
        {
            for (int i = 0; i < area.width; i++) dugHeights[area.y + k, area.x + i] = patch[k, i];
        }

        area = Grown(area, DigRules.SoftReach);
        // To see and to stand on at once, for next to nothing.
        terrainData.SetHeightsDelayLOD(area.x, area.y, Soften(ops, area));
        lastDugAt = Time.time;
        firstDugAt = unsettled ? firstDugAt : Time.time;
        unsettled = true;
        OpenAndShut(ops);
        dugSamples = anyDug ? Around(dugSamples, area) : area;
        anyDug = true;

        foreach (DigOp op in ops)
        {
            if (TryGetArea(op, out _))
            {
                Dug?.Invoke(op.point, RadiusOf(op) + 1f);
            }
        }
    }

    // How coarsely the ground may be drawn far off is worked out for the whole map in one go,
    // 9 ms and more, which every dig and every crater used to cost: now it is done once, when
    // it has been quiet for a moment. A server draws nothing.
    private const float QuietFor = 2f, AtLeastEvery = 10f;
    private float lastDugAt, firstDugAt;
    private bool unsettled;

    private void Update()
    {
        if (unsettled && !FrontAmbience.Headless && (Time.time - lastDugAt > QuietFor || Time.time - firstDugAt > AtLeastEvery))
        {
            unsettled = false;
            using FrameCosts.Taken cost = FrameCosts.Of("ground drawn anew");
            terrainData.SyncHeightmap();
        }
    }

    private float[,] Copy(float[,] from, RectInt area)
    {
        var patch = new float[area.height, area.width];

        for (int k = 0; k < area.height; k++)
        {
            for (int i = 0; i < area.width; i++) patch[k, i] = from[area.y + k, area.x + i];
        }

        return patch;
    }

    private RectInt Grown(RectInt area, int by)
    {
        int last = terrainData.heightmapResolution - 1;
        int left = Mathf.Max(0, area.xMin - by), bottom = Mathf.Max(0, area.yMin - by);
        return new RectInt(left, bottom, Mathf.Min(last + 1, area.xMax + by) - left, Mathf.Min(last + 1, area.yMax + by) - bottom);
    }

    // The ground as it is shown, for all those digs. Each spot by the walls that stood
    // there at the last dig near it: whoever joins late, and gets them all at once, sees
    // what the others do.
    private float[,] Soften(DigOp[] ops, RectInt area)
    {
        float[,] shown = terrainData.GetHeights(area.x, area.y, area.width, area.height);
        var done = new bool[area.height, area.width];
        float tall = terrainData.size.y, spacing = terrainData.size.x / (terrainData.heightmapResolution - 1);
        Vector3 origin = terrain.transform.position;

        for (int n = ops.Length - 1; n >= 0; n--)
        {
            if (!TryGetArea(ops[n], out RectInt dug))
            {
                continue;
            }

            RectInt show = Grown(dug, DigRules.SoftReach), all = Grown(show, DigRules.SoftReach);
            bool news = false;

            for (int k = show.yMin; k < show.yMax && !news; k++)
            {
                for (int i = show.xMin; i < show.xMax && !news; i++) news = !done[k - area.y, i - area.x];
            }

            if (!news)
            {
                continue;
            }

            float[,] hard = Copy(dugHeights, all), original = Copy(originalHeights, all);
            var allowed = new float[all.height, all.width];
            var soft = new float[all.height, all.width];

            for (int k = 0; k < all.height; k++)
            {
                for (int i = 0; i < all.width; i++)
                {
                    hard[k, i] *= tall;
                    original[k, i] *= tall;
                    allowed[k, i] = AllowedAt(origin.x + (all.x + i) * spacing, origin.z + (all.y + k) * spacing);
                }
            }

            // The same everywhere: by the spot itself.
            float Rough(int k, int i) => Mathf.PerlinNoise((all.x + i) * 0.31f + 17.3f, (all.y + k) * 0.31f + 5.9f) * 2f - 1f;
            DigRules.Soften(hard, original, allowed, spacing, HeldBy(ops[n].walls, all), Rough, soft);

            for (int k = show.yMin; k < show.yMax; k++)
            {
                for (int i = show.xMin; i < show.xMax; i++)
                {
                    if (done[k - area.y, i - area.x])
                    {
                        continue;
                    }

                    done[k - area.y, i - area.x] = true;
                    int row = k - all.y, column = i - all.x;
                    shown[k - area.y, i - area.x] = soft[row, column] == hard[row, column] || IsExact(ops[n].walls, origin.x + i * spacing, origin.z + k * spacing)
                        ? dugHeights[k, i] : soft[row, column] / tall;
                }
            }
        }

        return shown;
    }

    // Which neighbours (row, column, steps to the other) have a trench wall between
    // them: worked out once for the area. Null without walls.
    private System.Func<int, int, int, int, bool> HeldBy(Vector3[] walls, RectInt area)
    {
        if (walls == null || walls.Length == 0)
        {
            return null;
        }

        float spacing = terrainData.size.x / (terrainData.heightmapResolution - 1);
        Vector3 origin = terrain.transform.position;
        ushort[,] apart = FortificationManager.TrenchWallsBetween(walls, origin.x + area.x * spacing, origin.z + area.y * spacing, spacing, area.height, area.width);
        return (k, i, dk, di) => (apart[k, i] & (1 << ((dk + 1) * 3 + di + 1))) != 0;
    }

    private static RectInt Around(RectInt a, RectInt b)
    {
        int left = Mathf.Min(a.xMin, b.xMin), bottom = Mathf.Min(a.yMin, b.yMin);
        return new RectInt(left, bottom, Mathf.Max(a.xMax, b.xMax) - left, Mathf.Max(a.yMax, b.yMax) - bottom);
    }

    private float RadiusOf(DigOp op) => op.radiusScale <= DugOut ? DugoutReach : op.radiusScale < 0f ? ThrownUpReach
        : IsByHand(op) ? digRadius * DigRules.HandWider : digRadius * Mathf.Max(0.1f, op.radiusScale);

    // Scoops with a shovel or a pickaxe are the ones exactly 1x wide.
    private static bool IsByHand(DigOp op) => Mathf.Approximately(op.radiusScale, 1f);

    // The samples it reaches. Defensive: a bad op must never throw, because ops
    // are replayed in batches and one exception would lose the rest of the batch.
    private bool TryGetArea(DigOp op, out RectInt area)
    {
        area = default;

        if (terrain == null || !ServerValidation.IsFinite(op.point)
            || !ServerValidation.IsFinite(op.radiusScale) || !ServerValidation.IsFinite(op.scoopMultiplier)
            || !TryGetCentre(op.point, out int centerX, out int centerZ))
        {
            return false;
        }

        int last = terrainData.heightmapResolution - 1;
        int reach = Mathf.Max(1, Mathf.CeilToInt(RadiusOf(op) / (terrainData.size.x / last)));
        int minX = Mathf.Clamp(centerX - reach, 0, last), maxX = Mathf.Clamp(centerX + reach, 0, last);
        int minZ = Mathf.Clamp(centerZ - reach, 0, last), maxZ = Mathf.Clamp(centerZ + reach, 0, last);
        area = new RectInt(minX, minZ, maxX - minX + 1, maxZ - minZ + 1);
        return true;
    }

    private bool TryGetCentre(Vector3 point, out int centerX, out int centerZ)
    {
        Vector3 local = point - terrain.transform.position;
        float x = local.x / terrainData.size.x, z = local.z / terrainData.size.z;
        int last = terrainData.heightmapResolution - 1;
        centerX = Mathf.RoundToInt(x * last);
        centerZ = Mathf.RoundToInt(z * last);
        return x >= 0f && x <= 1f && z >= 0f && z <= 1f;
    }

    // One scoop or crater taken out of (or put back into) the patch, whose first
    // sample is at corner. Returns the most it moved anywhere, metres.
    private float Scoop(DigOp op, RectInt area, float[,] patch, Vector2Int corner, bool write)
    {
        float[,] before = Copy(patch, new RectInt(area.position - corner, area.size));
        var after = (float[,])before.Clone();

        bool dugout = op.radiusScale <= DugOut;

        if (dugout)
        {
            DigDugout(op, area, after);
        }
        else if (op.radiusScale < 0f)
        {
            ThrowUp(op, area, after);
        }
        else
        {
            TakeOut(op, area, after);
        }

        float tall = terrainData.size.y, spacing = terrainData.size.x / (terrainData.heightmapResolution - 1), moved = 0f;

        if (!dugout)
        {
            DigRules.Slide(before, after, spacing, DigRules.WalkSlope / tall, HeldBy(op.walls, area));
            if (op.walls != null) HoldDugouts(op.walls, area, before, after, patch, corner);
        }

        for (int k = 0; k < area.height; k++)
        {
            for (int i = 0; i < area.width; i++)
            {
                moved = Mathf.Max(moved, Mathf.Abs(after[k, i] - before[k, i]) * tall);
                if (write) patch[area.yMin - corner.y + k, area.xMin - corner.x + i] = after[k, i];
            }
        }

        return moved;
    }

    // patch: the samples of the area, from its first.
    private void TakeOut(DigOp op, RectInt area, float[,] patch)
    {
        Vector2Int corner = area.position;

        TryGetCentre(op.point, out int centerX, out int centerZ);
        float radius = RadiusOf(op);
        Vector3 origin = terrain.transform.position;
        float tall = terrainData.size.y;
        float spacing = terrainData.size.x / (terrainData.heightmapResolution - 1);
        float scoop = depthPerScoop * Mathf.Max(0.1f, op.scoopMultiplier) / tall;

        // Scoops by hand (the 1x wide ops from RequestDig, whatever the tool)
        // have a flat bottom and dig to one level floor; explosion craters
        // (wider) keep their bowl and dig a fixed depth below each spot
        // (DigRules).
        bool shovel = IsByHand(op);
        float scoopLowest = float.MaxValue, slope = DigRules.WalkSlope / tall;

        for (int pass = shovel ? 0 : 1; pass < 2; pass++)
        {
            for (int sampleZ = area.yMin; sampleZ < area.yMax; sampleZ++)
            {
                for (int sampleX = area.xMin; sampleX < area.xMax; sampleX++)
                {
                    float distance = new Vector2((sampleX - centerX) * spacing, (sampleZ - centerZ) * spacing).magnitude;

                    if (distance > radius)
                    {
                        continue;
                    }

                    float original = originalHeights[sampleZ, sampleX];
                    float x = origin.x + sampleX * spacing, z = origin.z + sampleZ * spacing;
                    float allowed = op.fill ? 0f : AllowedAt(x, z);
                    float bank = shovel && !op.fill ? DigRules.BankAt(BehindWalls(op.walls, x, z)) : float.MaxValue;
                    float own = original - (shovel ? Mathf.Min(allowed, bank) : DigRules.CraterAllowed(allowed, FromWalls(op.walls, x, z))) / tall;

                    float before = patch[sampleZ - corner.y, sampleX - corner.x];

                    if (pass == 0)
                    {
                        scoopLowest = Mathf.Min(scoopLowest, op.fill ? before : own);
                        continue;
                    }

                    // The slope behind a wall is kept to the letter, or scoop after
                    // scoop it would be gone.
                    float level = bank < allowed ? 0f : levelFloorSlopeAllowance * DigRules.AllowanceShare(allowed) / tall;
                    float lowest = DigRules.LowestHeight(own, scoopLowest, level, shovel && !op.fill);
                    float highest = original;

                    if (op.fill)
                    {
                        highest = Mathf.Min(original, DigRules.HeapHighest(scoopLowest, radius - distance, slope));
                    }
                    else if (!shovel || !HeldByWall(op, x, z))
                    {
                        lowest = Mathf.Max(lowest, DigRules.SideLowest(RimHeight(centerX, centerZ, sampleX, sampleZ, radius / spacing), radius - distance, slope));
                    }

                    patch[sampleZ - corner.y, sampleX - corner.x] =
                        DigRules.AfterScoop(before, highest, lowest, scoop * DigRules.Falloff(distance / radius, shovel), op.fill);
                }
            }
        }
    }

    // The map's own height where the way from the middle over this sample leaves the
    // scoop.
    private float RimHeight(int centerX, int centerZ, int sampleX, int sampleZ, float radius)
    {
        float dx = sampleX - centerX, dz = sampleZ - centerZ, away = Mathf.Sqrt(dx * dx + dz * dz);

        if (away < 0.5f)
        {
            // Its very middle: the lowest of the four ways out.
            return Mathf.Min(Mathf.Min(OriginalAt(centerX + radius, centerZ), OriginalAt(centerX - radius, centerZ)),
                Mathf.Min(OriginalAt(centerX, centerZ + radius), OriginalAt(centerX, centerZ - radius)));
        }

        return OriginalAt(centerX + dx / away * radius, centerZ + dz / away * radius);
    }

    private float OriginalAt(float sampleX, float sampleZ)
    {
        int last = originalHeights.GetLength(0) - 1;
        sampleX = Mathf.Clamp(sampleX, 0f, last);
        sampleZ = Mathf.Clamp(sampleZ, 0f, last);
        int i = Mathf.Min((int)sampleX, last - 1), k = Mathf.Min((int)sampleZ, last - 1);
        return Mathf.Lerp(Mathf.Lerp(originalHeights[k, i], originalHeights[k, i + 1], sampleX - i),
            Mathf.Lerp(originalHeights[k + 1, i], originalHeights[k + 1, i + 1], sampleX - i), sampleZ - k);
    }

    // Right before a trench wall, dug from its trench: no side is needed there, the
    // floor goes up to the boards.
    private static bool HeldByWall(DigOp op, float x, float z)
    {
        for (int i = 0; op.walls != null && i < op.walls.Length; i++)
        {
            if (FortificationManager.IsBeforeTrenchWall(op.walls[i], x, z, 1.5f) && FortificationManager.IsBeforeTrenchWall(op.walls[i], op.point.x, op.point.z))
            {
                return true;
            }
        }

        return false;
    }

    // Earth up to its slope against the back of the first wall, where it is lower
    // than that. Never on the floor before any of them, and past its ends only where
    // there is a bank to lean on: a trench may go on there. And what was left of the
    // side of the trench before the boards comes out, down to its floor.
    private void ThrowUp(DigOp op, RectInt area, float[,] patch)
    {
        if (op.walls == null || op.walls.Length == 0)
        {
            return;
        }

        Vector2Int corner = area.position;

        Vector3 origin = terrain.transform.position, wall = op.walls[0];
        float tall = terrainData.size.y, spacing = terrainData.size.x / (terrainData.heightmapResolution - 1);
        Vector3 back = Quaternion.Euler(0f, wall.z, 0f) * Vector3.forward;
        var raised = new List<(int z, int x, float height)>();
        float trench = float.MaxValue;

        for (int pass = 0; pass < 2; pass++)
        {
            for (int sampleZ = area.yMin; sampleZ < area.yMax; sampleZ++)
            {
                for (int sampleX = area.xMin; sampleX < area.xMax; sampleX++)
                {
                    float x = origin.x + sampleX * spacing, z = origin.z + sampleZ * spacing;
                    float height = patch[sampleZ - corner.y, sampleX - corner.x];

                    if (pass == 0)
                    {
                        if (FortificationManager.IsBeforeTrenchWall(wall, x, z)) trench = Mathf.Min(trench, height);
                        continue;
                    }

                    // Past the ends it goes up again, no steeper than it can be walked.
                    if (!FortificationManager.IsBeforeTrenchWall(wall, x, z, 2.2f, 1.6f, out float past))
                    {
                        continue;
                    }

                    float lowest = Mathf.Max(originalHeights[sampleZ, sampleX] - AllowedAt(x, z) / tall, trench + DigRules.WalkSlope * past / tall);
                    bool held = false;

                    for (int i = 1; i < op.walls.Length && !held; i++)
                    {
                        held = FortificationManager.BehindTrenchWall(op.walls[i], x, z, out _) < ThrownUpDeep;
                    }

                    if (!held && lowest < height)
                    {
                        raised.Add((sampleZ - corner.y, sampleX - corner.x, lowest));
                    }
                }
            }
        }

        for (int sampleZ = area.yMin; sampleZ < area.yMax; sampleZ++)
        {
            for (int sampleX = area.xMin; sampleX < area.xMax; sampleX++)
            {
                float x = origin.x + sampleX * spacing, z = origin.z + sampleZ * spacing;
                float behind = FortificationManager.BehindTrenchWall(wall, x, z, out bool past);
                float before = patch[sampleZ - corner.y, sampleX - corner.x], original = originalHeights[sampleZ, sampleX];
                float slope = original - DigRules.BankAt(behind) / tall;

                if (behind > ThrownUpDeep || slope <= before)
                {
                    continue;
                }

                bool floor = false;

                for (int i = 1; i < op.walls.Length && !floor; i++)
                {
                    floor = FortificationManager.IsBeforeTrenchWall(op.walls[i], x, z);
                }

                if (past && !floor)
                {
                    int farX = Mathf.Clamp(Mathf.RoundToInt(sampleX + back.x * 1.5f / spacing), area.xMin, area.xMax - 1);
                    int farZ = Mathf.Clamp(Mathf.RoundToInt(sampleZ + back.z * 1.5f / spacing), area.yMin, area.yMax - 1);
                    floor = originalHeights[farZ, farX] - patch[farZ - corner.y, farX - corner.x] > 0.6f / tall;
                }

                if (!floor)
                {
                    raised.Add((sampleZ - corner.y, sampleX - corner.x, slope));
                }
            }
        }

        foreach ((int z, int x, float height) in raised)
        {
            patch[z, x] = height;
        }
    }

    // Metres behind the nearest of those whose earth it is part of.
    private static float BehindWalls(Vector3[] walls, float x, float z)
    {
        float nearest = float.MaxValue;

        for (int i = 0; walls != null && i < walls.Length; i++)
        {
            // What lies before another is its trench.
            if (FortificationManager.IsBeforeTrenchWall(walls[i], x, z))
            {
                return float.MaxValue;
            }

            nearest = Mathf.Min(nearest, FortificationManager.BehindTrenchWall(walls[i], x, z, out _));
        }

        return nearest;
    }

    // Metres to the boards of the nearest of them.
    private static float FromWalls(Vector3[] walls, float x, float z)
    {
        float nearest = float.MaxValue;

        if (walls != null)
        {
            foreach (Vector3 wall in walls)
            {
                nearest = Mathf.Min(nearest, FortificationManager.FromTrenchWall(wall, x, z));
            }
        }

        return nearest;
    }

    // Whether a scoop there would still change anything worth seeing: false once
    // it is as deep as it goes.
    public bool MovesEarth(Vector3 point, bool fill)
    {
        return Moves(ByHand(point, fill, 1f));
    }

    private bool Moves(DigOp op)
    {
        if (originalHeights == null || !TryGetArea(op, out RectInt area))
        {
            return false;
        }

        return Scoop(op, area, Copy(dugHeights, area), area.position, false) > 0.01f;
    }
}
