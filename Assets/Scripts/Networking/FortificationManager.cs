using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

// Server-authoritative blueprint/build system (Engineer class notes):
// - The placer drops a BLUEPRINT: visible, no collision, no function.
// - Anyone on the team builds it by holding F nearby (shovel work);
//   Engineers build at 2x. Multiple builders stack additively.
// - Progress persists if builders walk away (checkpoint behavior).
// - Completed structures have health, block/slow/damage per type, can be
//   damaged by enemy fire and repaired by friendly shovel work.
// - Class boundaries: Engineer owns structures and wire; the ammo box
//   belongs to Support and the med box to Medic.
public partial class FortificationManager : NetworkBehaviour
{
    public static FortificationManager Instance { get; private set; }

    [Header("Placement Rules")]
    public float maxPlaceDistance = 6f;

    [Tooltip("Lenient by design — players are allowed to build creatively on slopes; the structure stays upright regardless.")]
    public float maxGroundAngle = 50f;

    [Tooltip("Max structures of the SAME type allowed within stacking range of each other (1 on the ground + 1 on top).")]
    public int maxSameTypeStack = 2;
    public float stackCheckRadius = 1.5f;

    [Header("Team Supplies")]
    [Tooltip("Each team's build pool at round start. Placing costs supplies; the pool grows over time.")]
    public int startingSupplies = 60;
    public int suppliesPerTick = 10;
    public float supplyTickInterval = 10f;
    public int suppliesCap = 300;

    // Income rate for the build menu header.
    public float SuppliesPerMinute =>
        supplyTickInterval <= 0f ? 0f : suppliesPerTick * (60f / supplyTickInterval);

    // Per-team build resources, server-written.
    private readonly SyncVar<int> syncAlliedSupplies = new SyncVar<int>();
    private readonly SyncVar<int> syncCentralSupplies = new SyncVar<int>();
    private float supplyTimer;

    public int GetSupplies(Team team)
    {
        return team == Team.CentralPowers ? syncCentralSupplies.Value : syncAlliedSupplies.Value;
    }

    // Pays for something that is not a structure (manning a garrison post).
    public bool ServerTrySpendSupplies(Team team, int cost)
    {
        if (!IsServerInitialized || team == Team.Neutral || cost < 0)
        {
            return false;
        }

        SyncVar<int> pool = team == Team.CentralPowers ? syncCentralSupplies : syncAlliedSupplies;

        if (pool.Value < cost)
        {
            return false;
        }

        pool.Value -= cost;
        return true;
    }

    // Pieces whose whole point is sitting where the player put them, rather
    // than on the ground: they neither snap down on placement nor settle
    // with the terrain afterwards.
    public static bool KeepsPlacedHeight(FortificationType type)
    {
        return type == FortificationType.MakeshiftFloor
            || type == FortificationType.CorrugatedRoof
            || type == FortificationType.Dugout;
    }

    // Trench walls stand with their base locked on the dig limit (the lowest
    // the ground can ever be dug there) and never move. On open ground only
    // the top shows, a little less cover than sandbags; dig in front of one and
    // it becomes a full-height trench wall. Terrain only, not on structures.
    public static bool LockedToDigLimit(FortificationType type)
    {
        return IsTrenchWall(type);
    }

    public static bool IsTrenchWall(FortificationType type)
    {
        return type == FortificationType.TrenchWall || type == FortificationType.OldTrenchWall;
    }

    public const float TrenchWallHalfLength = 1.5f;   // the model is 3.05 m long

    // From its middle to its face.
    public static float TrenchWallHalfThick => ShapeOf(FortificationType.TrenchWall).extents.z;

    // World y of a trench wall's base for a wall at this ground point.
    public static float TrenchWallBaseY(Vector3 groundPoint, float yaw)
    {
        Vector3 along = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        TerrainDigManager dig = TerrainDigManager.Instance;
        return dig != null ? dig.DigLimitY(groundPoint, along, TrenchWallHalfLength) : groundPoint.y - 1f;
    }

    // Metres from a spot to the boards of a trench wall (x, z, yaw).
    public static float FromTrenchWall(Vector3 wall, float x, float z)
    {
        InWallAxes(wall, x, z, out float along, out float across);
        float past = Mathf.Max(0f, Mathf.Abs(along) - TrenchWallHalfLength), off = Mathf.Max(0f, Mathf.Abs(across) - TrenchWallHalfThick);
        return Mathf.Sqrt(past * past + off * off);
    }

    // The same for a wall that looks at its earth: metres behind its boards, more
    // than any slope past its ends (past), and none at all before it.
    public static float BehindTrenchWall(Vector3 wall, float x, float z, out bool past)
    {
        InWallAxes(wall, x, z, out float along, out float across);
        past = Mathf.Abs(along) > TrenchWallHalfLength;

        // The ground is only felt for every 0.6 m: any nearer and it would come
        // through the boards.
        return across < 0.5f ? float.MaxValue : DigRules.BehindWall(across - TrenchWallHalfThick, Mathf.Abs(along) - TrenchWallHalfLength);
    }

    private static readonly Collider[] blastNear = new Collider[96];

    // What gets through of a blast to a man at a trench wall or the map's old boards, see
    // BlastCover. 1 = all of it.
    public static float BlastThroughWalls(Vector3 burst, Vector3 feet)
    {
        bool Shelters(Vector3 foot, float yaw, float halfLong, float halfThick, float top)
        {
            float reach = halfLong + BlastCover.Near;
            if (Mathf.Abs(foot.x - feet.x) > reach || Mathf.Abs(foot.z - feet.z) > reach) return false;
            Quaternion own = Quaternion.Euler(0f, -yaw, 0f);
            Vector3 man = own * (feet - foot), from = own * (burst - foot);
            return BlastCover.Shelters(man.x, man.z, from.x, from.z, halfLong, halfThick, top - feet.y);
        }

        float through = 1f;

        foreach (FortificationStructure wall in FortificationStructure.All)
        {
            if (wall == null || !wall.complete || !IsTrenchWall(wall.type)) continue;
            float left = wall.type == FortificationType.TrenchWall ? BlastCover.TrenchWall : BlastCover.OldBoards;
            if (left >= through) continue;
            Bounds shape = ShapeOf(wall.type, wall.span);
            Transform at = wall.transform;
            Vector3 foot = at.position + Quaternion.Euler(0f, at.eulerAngles.y, 0f) * new Vector3(shape.center.x, 0f, shape.center.z);
            if (Shelters(foot, at.eulerAngles.y, shape.extents.x, shape.extents.z, at.position.y + shape.max.y)) through = left;
        }

        if (through <= BlastCover.OldBoards) return through;

        // There are a thousand of these on a map: only those round him.
        int count = Physics.OverlapSphereNonAlloc(feet + Vector3.up, BlastCover.Near + 0.5f, blastNear, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            TrenchBoards boards = blastNear[i].GetComponentInParent<TrenchBoards>();
            if (boards == null) continue;
            Vector3 half = boards.Half, foot = boards.Foot;
            if (Shelters(foot, boards.Yaw, half.x, half.z, foot.y + half.y * 2f)) return BlastCover.OldBoards;
        }

        return through;
    }

    // Whether it stands between two spots, or on one of them.
    public static bool TrenchWallBetween(Vector3 wall, float x, float z, float otherX, float otherZ)
    {
        InWallAxes(wall, x, z, out float along, out float across);
        InWallAxes(wall, otherX, otherZ, out float otherAlong, out float otherAcross);
        float thick = TrenchWallHalfThick + 0.08f, end = TrenchWallHalfLength + 0.3f;
        return Mathf.Abs(along) < end && Mathf.Abs(otherAlong) < end
            && (Mathf.Abs(across) < thick || Mathf.Abs(otherAcross) < thick || across < 0f != otherAcross < 0f);
    }

    // The same for a whole field of spots and each of its neighbours: a bit for every
    // step ((row + 1) * 3 + column + 1) with a wall in between.
    public static ushort[,] TrenchWallsBetween(Vector3[] walls, float fromX, float fromZ, float step, int rows, int columns)
    {
        var apart = new ushort[rows, columns];
        var along = new float[rows, columns];
        var across = new float[rows, columns];
        float thick = TrenchWallHalfThick + 0.08f, end = TrenchWallHalfLength + 0.3f;

        foreach (Vector3 wall in walls)
        {
            float cos = Mathf.Cos(wall.z * Mathf.Deg2Rad), sin = Mathf.Sin(wall.z * Mathf.Deg2Rad);

            for (int k = 0; k < rows; k++)
            {
                for (int i = 0; i < columns; i++)
                {
                    float dx = fromX + i * step - wall.x, dz = fromZ + k * step - wall.y;
                    along[k, i] = dx * cos - dz * sin;
                    across[k, i] = dx * sin + dz * cos;
                }
            }

            for (int k = 0; k < rows; k++)
            {
                for (int i = 0; i < columns; i++)
                {
                    if (Mathf.Abs(along[k, i]) >= end || Mathf.Abs(across[k, i]) > thick + step * 1.5f)
                    {
                        continue;
                    }

                    for (int side = 0; side < 9; side++)
                    {
                        int dk = k + side / 3 - 1, di = i + side % 3 - 1;

                        if (side != 4 && dk >= 0 && di >= 0 && dk < rows && di < columns && Mathf.Abs(along[dk, di]) < end
                            && (Mathf.Abs(across[k, i]) < thick || Mathf.Abs(across[dk, di]) < thick || across[k, i] < 0f != across[dk, di] < 0f))
                        {
                            apart[k, i] |= (ushort)(1 << side);
                        }
                    }
                }
            }
        }

        return apart;
    }

    // The floor of its trench, this far out from the wall.
    public static bool IsBeforeTrenchWall(Vector3 wall, float x, float z, float reach = 2.6f)
    {
        return IsBeforeTrenchWall(wall, x, z, reach, 0.1f, out _);
    }

    // ends: metres past its ends that still count; past: how far past them it is.
    public static bool IsBeforeTrenchWall(Vector3 wall, float x, float z, float reach, float ends, out float past)
    {
        InWallAxes(wall, x, z, out float along, out float across);
        past = Mathf.Max(0f, Mathf.Abs(along) - TrenchWallHalfLength);
        return across < 0.4f && across > -reach && past < ends;
    }

    private static void InWallAxes(Vector3 wall, float x, float z, out float along, out float across)
    {
        float turn = wall.z * Mathf.Deg2Rad, dx = x - wall.x, dz = z - wall.y;
        along = dx * Mathf.Cos(turn) - dz * Mathf.Sin(turn);
        across = dx * Mathf.Sin(turn) + dz * Mathf.Cos(turn);
    }

    // Which way a wall looks at the earth it holds up (x, z, yaw), going by the
    // ground either side of it as it is now. False: it holds up none.
    public static bool TryTurnToEarth(Vector3 foot, float yaw, out Vector3 wall)
    {
        wall = new Vector3(foot.x, foot.z, yaw);
        Terrain terrain = Terrain.activeTerrain;

        if (terrain == null)
        {
            return false;
        }

        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float before = 0f, behind = 0f;

        for (int i = -1; i <= 1; i++)
        {
            Vector3 off = turn * new Vector3(0f, 0f, TrenchWallHalfThick + 0.5f), at = foot + turn * new Vector3(i * TrenchWallHalfLength * 0.8f, 0f, 0f);
            behind += terrain.SampleHeight(at + off) / 3f;
            before += terrain.SampleHeight(at - off) / 3f;
        }

        int side = DigRules.BankSide(before, behind);
        wall.z = side < 0 ? Mathf.Repeat(yaw + 180f, 360f) : yaw;
        return side != 0;
    }

    // The finished ones round a spot that hold up earth, or null. By the pieces that
    // stand there, so that who digs and the server come to the same.
    public static Vector3[] WallsWithEarth(Vector3 point, float reach, int most)
    {
        List<Vector3> near = null;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (!IsTrenchWall(structure.type) || !structure.complete)
            {
                continue;
            }

            Vector3 foot = structure.transform.position;

            if (FromTrenchWall(new Vector3(foot.x, foot.z, structure.transform.eulerAngles.y), point.x, point.z) <= reach
                && TryTurnToEarth(foot, structure.transform.eulerAngles.y, out Vector3 wall))
            {
                (near ??= new List<Vector3>()).Add(wall);
            }
        }

        near?.Sort((a, b) => FromTrenchWall(a, point.x, point.z).CompareTo(FromTrenchWall(b, point.x, point.z)));
        return WithDugouts(near, point, reach, most, FinishedDugouts());
    }

    // Behind these the earth is still to be thrown up, once nobody stands in the way.
    private readonly List<StructureRecord> earthToThrowUp = new List<StructureRecord>();

    private void ServerThrowUpEarth()
    {
        for (int i = earthToThrowUp.Count - 1; i >= 0; i--)
        {
            StructureRecord wall = earthToThrowUp[i];
            bool gone = !serverStructures.Contains(wall) || TerrainDigManager.Instance == null;

            if (!gone && SomebodyBehind(wall))
            {
                continue;
            }

            earthToThrowUp.RemoveAt(i);

            if (!gone)
            {
                TerrainDigManager.Instance.ServerThrowUpEarth(wall.position, wall.yaw);
            }
        }
    }

    // He would be buried.
    private static bool SomebodyBehind(StructureRecord record)
    {
        if (!TryTurnToEarth(record.position, record.yaw, out Vector3 wall))
        {
            return false;
        }

        foreach (PlayerNetworkSetup player in FindObjectsByType<PlayerNetworkSetup>())
        {
            Vector3 at = player.transform.position;

            if (Mathf.Abs(at.y - record.position.y) < 4f && BehindTrenchWall(wall, at.x, at.z, out _) < 3f)
            {
                return true;
            }
        }

        return false;
    }

    // The nearest finished ones within reach of a blast, or null.
    public Vector3[] ServerTrenchWallsNear(Vector3 point, float reach, int most)
    {
        List<Vector3> near = null;

        foreach (StructureRecord record in serverStructures)
        {
            if (!IsTrenchWall(record.type) || !record.Complete)
            {
                continue;
            }

            var wall = new Vector3(record.position.x, record.position.z, record.yaw);

            if (FromTrenchWall(wall, point.x, point.z) <= reach)
            {
                (near ??= new List<Vector3>()).Add(wall);
            }
        }

        near?.Sort((a, b) => FromTrenchWall(a, point.x, point.z).CompareTo(FromTrenchWall(b, point.x, point.z)));
        return WithDugouts(near, point, reach, most, ServerFinishedDugouts());
    }

    // Thrown deployables (ammo/med/toolbox): no collision, no blueprint
    // stage, one active per player per type, AOE effect while placed.
    public static bool IsDeployableCrate(FortificationType type)
    {
        return type == FortificationType.AmmoCrate
            || type == FortificationType.MedCrate
            || type == FortificationType.Toolbox
            || type == FortificationType.Mortar;
    }

    // span: of a piece that is made to measure (Stretches), its length and rise; of
    // sandbags, which half it is (IsHalf).
    public static int GetCost(FortificationType type, Vector2 span = default)
    {
        if (IsHalf(type, span))
        {
            return Mathf.CeilToInt(GetCost(type) * 0.5f);
        }

        switch (type)
        {
            case FortificationType.LowWire: return 8;
            case FortificationType.HighWire: return 12;
            // Cheap and quick: a trench takes many, and has to be dug as well.
            case FortificationType.TrenchWall: return 15;
            case FortificationType.FireStep: return 8;
            case FortificationType.AmmoCrate: return 5;
            case FortificationType.MedCrate: return 5;
            case FortificationType.Toolbox: return 5;
            case FortificationType.DuckBoards: return 6;
            case FortificationType.CorrugatedRoof: return Mathf.RoundToInt(10f * BuildRules.RoofShare(span.x));
            case FortificationType.Ladder: return 6;
            case FortificationType.MakeshiftFloor: return 8;
            case FortificationType.Dugout: return DugoutRules.Cost;
            default: return 10;
        }
    }

    [Header("Build Rules")]
    public float buildInteractRange = 4.5f;

    [Header("Wire")]
    public float wireDamagePerSecond = 15f;

    [Tooltip("Entry damage multiplier cap: hitting wire at full sprint costs up to this many times the base entry bite.")]
    public float wireEntrySpeedCap = 3f;

    [Tooltip("Damage multiplier for a DOWNED player lying in enemy wire. 1 = full damage (wire can finish them before a " +
        "medic arrives), 0 = none (only bleedout or enemy fire can), in between = reduced.")]
    [Range(0f, 1f)]
    public float wireDamageToDownedMultiplier = 1f;

    // Last known positions, only used to measure how fast a player was
    // moving at the moment they FIRST hit wire (before the slow applies).
    private readonly Dictionary<int, Vector3> wireLastPositions = new Dictionary<int, Vector3>();

    [Header("Crate Effects")]
    public float crateEffectRadius = 3.5f;
    public float crateEffectInterval = 2f;
    public int ammoPerTick = 5;

    [Tooltip("Med crates tick twice as fast as ammo crates, healing this much per tick.")]
    public float medHealPerTick = 4f;
    private float medEffectTimer;

    [Header("Toolbox (Engineer)")]
    [Tooltip("Build/repair speed multiplier for work done inside a friendly toolbox's radius.")]
    public float toolboxWorkMultiplier = 2f;

    [Tooltip("Fraction of a structure's max health auto-repaired per second by a nearby friendly toolbox.")]
    public float toolboxAutoRepairPerSecond = 0.01f;

    private float toolboxRepairTimer;

    public static string GetDisplayName(FortificationType type)
    {
        switch (type)
        {
            case FortificationType.LowWire: return "Low Wire";
            case FortificationType.HighWire: return "High Wire";
            case FortificationType.TrenchWall: return "Trench Wall";
            case FortificationType.OldTrenchWall: return "Old Trench Wall";
            case FortificationType.AmmoCrate: return "Ammo Box";
            case FortificationType.MedCrate: return "Med Box";
            case FortificationType.Toolbox: return "Toolbox";
            case FortificationType.DuckBoards: return "Duck Boards";
            case FortificationType.CorrugatedRoof: return "Corrugated Roof";
            case FortificationType.Ladder: return "Ladder";
            case FortificationType.MakeshiftFloor: return "Makeshift Floor";
            case FortificationType.FireStep: return "Fire Step";
            case FortificationType.Dugout: return "Dugout";
            case FortificationType.Mortar: return "Trench Mortar";
            default: return "Sandbags";
        }
    }

    // Seconds of shovel work at 1x to complete.
    public static float GetBuildTime(FortificationType type, Vector2 span = default)
    {
        if (IsHalf(type, span))
        {
            return GetBuildTime(type) * 0.5f;
        }

        switch (type)
        {
            case FortificationType.LowWire: return 15f;
            case FortificationType.HighWire: return 25f;
            case FortificationType.TrenchWall:
            case FortificationType.OldTrenchWall: return 15f;
            case FortificationType.FireStep: return 8f;
            case FortificationType.AmmoCrate: return 10f;
            case FortificationType.MedCrate: return 10f;
            case FortificationType.Toolbox: return 10f;
            case FortificationType.DuckBoards: return 8f;
            case FortificationType.CorrugatedRoof: return 14f * BuildRules.RoofShare(span.x);
            case FortificationType.Ladder: return 8f;
            case FortificationType.MakeshiftFloor: return 10f;
            case FortificationType.Dugout: return DugoutRules.BuildSeconds;
            default: return 20f;
        }
    }

    // Structure HP. Sandbags per design: ~100 rifle shots.
    public static float GetMaxHealth(FortificationType type, Vector2 span = default)
    {
        if (IsHalf(type, span))
        {
            return GetMaxHealth(type) * 0.5f;
        }

        switch (type)
        {
            case FortificationType.LowWire: return 800f;
            case FortificationType.HighWire: return 1500f;
            // Boards: five blows of an axe or two howitzer shells.
            case FortificationType.TrenchWall: return 6000f;
            case FortificationType.OldTrenchWall: return 3000f;
            case FortificationType.FireStep: return 1500f;
            case FortificationType.AmmoCrate: return 500f;
            case FortificationType.MedCrate: return 500f;
            case FortificationType.Toolbox: return 500f;
            // Trench furniture is timber and sheet metal, not cover — it
            // gives way far sooner than a sandbag line.
            case FortificationType.DuckBoards: return 1500f;
            case FortificationType.CorrugatedRoof: return 2000f * BuildRules.RoofShare(span.x);
            case FortificationType.Ladder: return 1200f;
            case FortificationType.MakeshiftFloor: return 1800f;
            case FortificationType.Dugout: return DugoutRules.Health;
            case FortificationType.Mortar: return MortarRules.Health;
            default: return 10000f;
        }
    }

    private class StructureRecord
    {
        public int id;
        public FortificationType type;
        public Team team;
        public Vector3 position;
        public float yaw;
        // Made to measure (Stretches): how long, and how much higher at its far end.
        // Sandbags: which half (IsHalf); none = still a blueprint of the whole.
        public Vector2 span;
        public float progress;
        public float health;
        public int placerClientId;
        public bool dirty;

        // Height above the terrain surface at the moment of placement (0 on
        // the ground, ~1 for a stacked one). Replicated so every client —
        // including late joiners looking at already-dug ground — settles the
        // structure to the same height.
        public float terrainOffset;

        // Highest 25% build checkpoint banked so far (0, .25, .5, .75).
        // Progress is never allowed to drop below this.
        public float buildCheckpoint;

        // A thrown crate still in the air: it dispenses, but clients only get
        // its visual when it lands, so late joiners must not be sent it yet.
        public bool inFlight;

        // Built by the server from the map (MapFortification), not by a
        // player: no supplies back when it is torn down.
        public bool mapPlaced;

        // Where it sits now (Settled), until the ground near it changes.
        public Vector3 settled;
        public bool settledKnown;

        public bool Complete => progress >= 1f;

        // A dugout with rubble in its doorway: nothing else ever takes health from one.
        public bool BlownUp => type == FortificationType.Dugout && Complete && health < DugoutRules.Health;
        public bool repairPaid;
    }

    private readonly List<StructureRecord> serverStructures = new List<StructureRecord>();
    // clientId -> structure id being worked on (build or repair).
    private readonly Dictionary<int, int> serverActiveBuilders = new Dictionary<int, int>();
    private readonly Dictionary<int, FortificationStructure> clientStructures = new Dictionary<int, FortificationStructure>();
    private int nextStructureId;
    private float crateEffectTimer;
    private float wireDamageTimer;
    private float syncTimer;

    // The map's own wire is built on the first server frame of every round:
    // by then the terrain has been reset too, so it sits on the real ground.
    private bool mapFortificationsPlaced;

    private void Awake()
    {
        Instance = this;
    }

    // Without this a torn-down manager stays the live Instance across a
    // scene reload, and every world effect silently routes into a destroyed
    // object.
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        LadderClimbZone.AddToTheMapsOwn();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        // A second game hosted without starting the program again begins with
        // nothing of the first.
        ServerForget();
        syncAlliedSupplies.Value = startingSupplies;
        syncCentralSupplies.Value = startingSupplies;
        TerrainDigManager.Dug += ServerGroundDug;
        TerrainDigManager.GroundReset += ServerGroundReset;
        ServerManager.OnRemoteConnectionState += ServerSomebodyLeft;
    }

    // His number is given to the next who joins: what he placed is nobody's then.
    private void ServerSomebodyLeft(NetworkConnection who, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != RemoteConnectionState.Stopped)
        {
            return;
        }

        ServerTakeMortar(who.ClientId);

        foreach (StructureRecord record in serverStructures)
        {
            if (record.placerClientId == who.ClientId && !IsDeployableCrate(record.type))
            {
                record.placerClientId = -1;
            }
        }
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        TerrainDigManager.Dug -= ServerGroundDug;
        TerrainDigManager.GroundReset -= ServerGroundReset;
        ServerManager.OnRemoteConnectionState -= ServerSomebodyLeft;
        StopAllCoroutines();
        serverEliteClock = -1f;
        ServerForget();
        ForgetStructures();
    }

    // The next server counts its structures from 0 again: what is left of this
    // one's would stand in the place of the new ones.
    public override void OnStopClient()
    {
        base.OnStopClient();
        ForgetStructures();

        // What was falling, drifting or burning there stays there.
        ClientClearStrikes();
        SmokeField.ClearAll();
        FireField.ClearAll();
    }

    private void ServerForget()
    {
        serverStructures.Clear();
        earthToThrowUp.Clear();
        ServerForgetDugouts();
        serverActiveBuilders.Clear();
        wireLastPositions.Clear();
        playersInWirePreviousTick.Clear();
        playersInWireCurrentTick.Clear();
        supplyTimer = 0f;
        mapFortificationsPlaced = false;
    }

    private void ForgetStructures()
    {
        foreach (FortificationStructure structure in clientStructures.Values)
        {
            if (structure != null)
            {
                Destroy(structure.gameObject);
            }
        }

        clientStructures.Clear();
    }

    private void ServerGroundDug(Vector3 point, float radius)
    {
        foreach (StructureRecord record in serverStructures)
        {
            if (HorizontalDistance(record.position, point) < radius + 3f)
            {
                record.settledKnown = false;
            }
        }
    }

    private void ServerGroundReset()
    {
        foreach (StructureRecord record in serverStructures)
        {
            record.settledKnown = false;
        }
    }

    private StructureRecord FindRecord(int structureId)
    {
        foreach (StructureRecord record in serverStructures)
        {
            if (record.id == structureId)
            {
                return record;
            }
        }

        return null;
    }

    // Dictionary lookup through the connection rather than a scene-wide
    // search: this runs for every active builder every frame.
    private PlayerNetworkSetup FindPlayerByClientId(int clientId)
    {
        if (ServerManager == null
            || !ServerManager.Clients.TryGetValue(clientId, out NetworkConnection connection)
            || connection == null || connection.FirstObject == null)
        {
            return null;
        }

        return connection.FirstObject.GetComponent<PlayerNetworkSetup>();
    }

    // A new match on the same server: every structure (and any crate, grenade,
    // fire or flare still running) goes, and supplies restart. keepWorks: the
    // next round of the same match, in which what the players built stands as the
    // last round left it; the map's own is put back as it was.
    public void ServerResetForNewMatch(bool keepWorks = false)
    {
        if (!IsServerInitialized)
        {
            return;
        }

        StopAllCoroutines();
        ServerClearStrikes();

        var kept = new List<StructureRecord>();

        foreach (StructureRecord record in serverStructures)
        {
            if (keepWorks && !record.mapPlaced && !IsDeployableCrate(record.type))
            {
                kept.Add(record);
                continue;
            }

            BroadcastRemoveStructure(record.id);
        }

        ServerForget();
        serverStructures.AddRange(kept);
        syncAlliedSupplies.Value = startingSupplies;
        syncCentralSupplies.Value = startingSupplies;
    }

    // Builds every MapFortification in the scene, finished and at full
    // health, for the team it belongs to.
    // MapPiecesAFrame of them a frame (the whole map in half a second, behind the deploy
    // screen): all at once every player's picture stood still for a third of a second.
    private const int MapPiecesAFrame = 20;

    private System.Collections.IEnumerator ServerPlaceMapFortifications()
    {
        int placed = 0, looked = 0;

        foreach (MapFortification marker in FindObjectsByType<MapFortification>())
        {
            if (++looked % MapPiecesAFrame == 0)
            {
                yield return null;
            }

            if (marker == null || IsDeployableCrate(marker.type) || marker.team == Team.Neutral)
            {
                continue;
            }

            Vector3 position = marker.transform.position;
            float yaw = Mathf.Repeat(marker.transform.eulerAngles.y, 360f);

            // Something of the players' stands there from the last round.
            if (ServerIsTaken(marker.type, position, yaw))
            {
                continue;
            }

            // Same rule as a player-built wall (the marker was put there by it too).
            if (LockedToDigLimit(marker.type) && TerrainDigManager.Instance != null)
            {
                position.y = TrenchWallBaseY(position, yaw);
            }

            Vector2 span = marker.half && ComesInHalves(marker.type) ? new Vector2(-1f, 0f) : Vector2.zero;
            StructureRecord record = new StructureRecord
            {
                id = nextStructureId++,
                type = marker.type,
                team = marker.team,
                position = position,
                yaw = yaw,
                span = span,
                progress = 1f,
                health = GetMaxHealth(marker.type, span),
                placerClientId = -1,
                terrainOffset = HeightAboveTerrain(marker.type, position, yaw, span),
                buildCheckpoint = 0.75f,
                mapPlaced = true
            };

            placed++;

            if (ComesInHalves(record.type) && span.x == 0f)
            {
                ServerSplit(record);
                continue;
            }

            serverStructures.Add(record);
            BroadcastSpawnStructure(record);
        }

        if (placed > 0)
        {
            Debug.Log("[Fortifications] Map structures built: " + placed + ".");
        }
    }

    private bool ServerIsTaken(FortificationType type, Vector3 position, float yaw)
    {
        foreach (StructureRecord record in serverStructures)
        {
            // An old wall stays away for good once a finished one took its place.
            if (type == FortificationType.OldTrenchWall && record.Complete && TakesThePlaceOf(record, position, yaw))
            {
                return true;
            }

            if (record.type == FortificationType.Dugout && Shuts(record.position, record.yaw, type, position, yaw, default))
            {
                return true;
            }

            if (!record.mapPlaced && record.type == type && HorizontalDistance(record.position, position) < stackCheckRadius)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TakesThePlaceOf(StructureRecord wall, Vector3 position, float yaw)
    {
        return (wall.type == FortificationType.TrenchWall || wall.type == FortificationType.Dugout) && HorizontalDistance(wall.position, position) < 1.2f
            && Mathf.Abs(Mathf.DeltaAngle(wall.yaw * 2f, yaw * 2f)) < 50f;
    }

    // A new trench wall is finished: the map's rotten one behind it goes.
    private void ServerReplaceOldWalls(StructureRecord wall)
    {
        foreach (StructureRecord old in serverStructures.FindAll(r => r.type == FortificationType.OldTrenchWall && TakesThePlaceOf(wall, r.position, r.yaw)))
        {
            ServerRemoveStructure(old);
        }
    }

    // ---- Placement ----

    [ServerRpc(RequireOwnership = false)]
    public void RequestPlace(FortificationType type, Vector3 position, float yaw, Vector2 span, NetworkConnection sender = null)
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

        // NaN slips through every distance comparison below, and an undefined
        // enum value would fall through to the default class rule. Crates are
        // thrown, never placed, so they do not come through here either.
        if (!ServerValidation.IsFinite(position) || !ServerValidation.IsFinite(yaw)
            || !ServerValidation.IsFinite(span.x) || !ServerValidation.IsFinite(span.y)
            || !System.Enum.IsDefined(typeof(FortificationType), type) || IsDeployableCrate(type))
        {
            Debug.Log("[Fortifications] Place rejected: invalid request.");
            return;
        }

        yaw = Mathf.Repeat(yaw, 360f);
        span = Stretches(type) ? span : IsHalf(type, span) ? new Vector2(Mathf.Sign(span.x), 0f) : Vector2.zero;

        if (!ClassCanPlace(setup.AssignedClass, type))
        {
            Debug.Log("[Fortifications] Place rejected: class cannot place " + type);
            return;
        }

        // The same rules the blueprint went by, with a little room for the lag.
        if (!TryPlace(type, position, yaw, span, sender.FirstObject.transform.position, 1.5f, out Vector3 stands, out string refusal, setup.AssignedTeam))
        {
            Debug.Log("[Fortifications] Place rejected: " + refusal + ".");
            return;
        }

        position = stands;

        // Again from the server's own list: two asked for at the same moment
        // are not both standing yet.
        var there = new List<(Vector3, float, Vector2)>();

        foreach (StructureRecord existing in serverStructures)
        {
            if (existing.type == type)
            {
                there.Add((existing.position, existing.yaw, existing.span));
            }
        }

        if (type == FortificationType.Dugout ? ServerHasDugoutAt(position, yaw, setup.AssignedTeam)
            : HowManyThere(type, position, yaw, span, there) >= MostInOnePlace(type))
        {
            Debug.Log("[Fortifications] Place rejected: stack limit for " + type + ".");
            return;
        }

        // One for each player, for as long as it stands.
        if (type == FortificationType.Dugout
            && serverStructures.Exists(r => r.type == type && r.team == setup.AssignedTeam && r.placerClientId == sender.ClientId))
        {
            Debug.Log("[Fortifications] Place rejected: client " + sender.ClientId + " has a dugout already.");
            return;
        }

        // Team supply pool pays for every placement.
        int cost = GetCost(type, span);
        SyncVar<int> pool = setup.AssignedTeam == Team.CentralPowers ? syncCentralSupplies : syncAlliedSupplies;

        if (pool.Value < cost)
        {
            Debug.Log("[Fortifications] Place rejected: not enough team supplies (" + pool.Value + "/" + cost + ").");
            return;
        }

        pool.Value -= cost;

        StructureRecord record = new StructureRecord
        {
            id = nextStructureId++,
            type = type,
            team = setup.AssignedTeam,
            position = position,
            yaw = yaw,
            span = span,
            progress = 0f,
            health = 0f,
            placerClientId = sender.ClientId,
            terrainOffset = StandsOnAWall(type, position) ? OnAWall : HeightAboveTerrain(type, position, yaw, span)
        };

        serverStructures.Add(record);

        Debug.Log("[Fortifications] Blueprint placed: " + type + " by client " + sender.ClientId);
        BroadcastSpawnStructure(record);
    }

    private static bool ClassCanPlace(PlayerClass playerClass, FortificationType type)
    {
        switch (type)
        {
            case FortificationType.OldTrenchWall:
                return false;     // only the map has them
            case FortificationType.AmmoCrate:
                return playerClass == PlayerClass.Support;
            case FortificationType.MedCrate:
                return playerClass == PlayerClass.Medic;
            case FortificationType.Toolbox:
                return playerClass == PlayerClass.Engineer;
            default:
                // Structures and wire are Engineer identity.
                return PlayerClasses.Get(playerClass).buildDigMultiplier > 1f;
        }
    }

    // ---- Building / repairing (hold F) ----

    // structureId -1 stops working.
    [ServerRpc(RequireOwnership = false)]
    public void SetBuilding(int structureId, NetworkConnection sender = null)
    {
        if (sender == null)
        {
            return;
        }

        if (structureId < 0)
        {
            serverActiveBuilders.Remove(sender.ClientId);
        }
        else
        {
            serverActiveBuilders[sender.ClientId] = structureId;
        }
    }

    // One call for all of them: 750 Updates a frame were the dearest script there was.
    private void LateUpdate()
    {
        for (int i = FortificationStructure.All.Count - 1; i >= 0; i--)
        {
            if (i < FortificationStructure.All.Count) FortificationStructure.All[i].Tick();
        }
    }

    private void Update()
    {
        if (!IsServerInitialized)
        {
            return;
        }

        if (!mapFortificationsPlaced)
        {
            mapFortificationsPlaced = true;
            StartCoroutine(ServerPlaceMapFortifications());
        }

        AdvanceBuilders(Time.deltaTime);
        ServerWatchDugouts();
        ServerTickElites();
        ServerTickWind();
        ServerTickMarks();
        ServerTickHelpers();

        // Supply pools grow as the game goes on.
        supplyTimer += Time.deltaTime;

        if (supplyTimer >= supplyTickInterval)
        {
            supplyTimer = 0f;
            syncAlliedSupplies.Value = Mathf.Min(suppliesCap, syncAlliedSupplies.Value + suppliesPerTick);
            syncCentralSupplies.Value = Mathf.Min(suppliesCap, syncCentralSupplies.Value + suppliesPerTick);
        }

        wireDamageTimer += Time.deltaTime;

        // Fast wire ticks: a sprinter crosses a wire strip in ~0.4s, so a
        // slow tick could miss them entirely.
        if (wireDamageTimer >= 0.1f)
        {
            ApplyWireDamage(wireDamageTimer);
            wireDamageTimer = 0f;
        }

        crateEffectTimer += Time.deltaTime;

        if (crateEffectTimer >= crateEffectInterval)
        {
            crateEffectTimer = 0f;
            ApplyCrateEffects(true);
        }

        medEffectTimer += Time.deltaTime;

        if (medEffectTimer >= crateEffectInterval * 0.5f)
        {
            medEffectTimer = 0f;
            ApplyCrateEffects(false);
        }

        toolboxRepairTimer += Time.deltaTime;

        if (toolboxRepairTimer >= 0.5f)
        {
            ApplyToolboxAutoRepair(toolboxRepairTimer);
            toolboxRepairTimer = 0f;
        }

        syncTimer += Time.deltaTime;

        if (syncTimer >= 0.4f)
        {
            syncTimer = 0f;
            SyncDirtyStructures();
            ServerThrowUpEarth();
        }
    }

    private void AdvanceBuilders(float deltaTime)
    {
        if (serverActiveBuilders.Count == 0)
        {
            return;
        }

        List<int> stale = null;

        foreach (KeyValuePair<int, int> entry in serverActiveBuilders)
        {
            StructureRecord record = FindRecord(entry.Value);
            PlayerNetworkSetup builder = FindPlayerByClientId(entry.Key);

            bool valid = record != null && builder != null;

            if (valid)
            {
                PlayerNetworkHealth builderHealth = builder.GetComponent<PlayerNetworkHealth>();

                valid = (builderHealth == null || builderHealth.State == PlayerLifeState.Alive)
                    && builder.AssignedTeam == record.team
                    && DistanceTo(record, builder.transform.position + Vector3.up * WorkHeight) <= buildInteractRange
                    && (record.type != FortificationType.Dugout || record.Complete && !record.BlownUp || MayWorkOnDugout(record));
            }

            if (!valid)
            {
                (stale ??= new List<int>()).Add(entry.Key);
                continue;
            }

            float multiplier = Mathf.Max(1f, PlayerClasses.Get(builder.AssignedClass).buildDigMultiplier) * EliteRules.WorkSpeed(builder.EliteStats);

            // A friendly toolbox in range doubles build and repair speed.
            if (HasToolboxCoverage(record))
            {
                multiplier *= toolboxWorkMultiplier;
            }

            float buildTime = GetBuildTime(record.type, record.span);
            float maxHealth = GetMaxHealth(record.type, record.span);

            if (!record.Complete)
            {
                bool wasComplete = record.Complete;
                // Banked quarters: once a 25/50/75% checkpoint is reached the
                // structure can never fall back below it, so partial work is
                // never wasted.
                record.progress = Mathf.Clamp(record.progress + multiplier * deltaTime / buildTime,
                    record.buildCheckpoint, 1f);

                // Not round somebody who stands where its room will be.
                if (record.Complete && record.type == FortificationType.Dugout && SomebodyIn(record.position, record.yaw))
                {
                    record.progress = 0.99f;
                }

                record.buildCheckpoint = Mathf.Min(0.75f, Mathf.Floor(record.progress * 4f) * 0.25f);
                record.health = record.progress * maxHealth;
                record.dirty = true;

                if (!wasComplete && record.Complete)
                {
                    record.health = maxHealth;

                    // Its hole first, on every screen: only then is there anything solid in it.
                    if (record.type == FortificationType.Dugout)
                    {
                        ServerDigDugout(record);
                    }

                    BroadcastStructureCompleted(record.id);

                    if (record.type == FortificationType.TrenchWall)
                    {
                        ServerReplaceOldWalls(record);
                        earthToThrowUp.Add(record);
                    }

                    if (ComesInHalves(record.type) && !IsHalf(record.type, record.span))
                    {
                        BroadcastRemoveStructure(record.id);
                        serverStructures.Remove(record);
                        ServerSplit(record);
                    }
                }
            }
            else if (record.health < maxHealth)
            {
                // A blown-up dugout costs what a new one does, once, as somebody begins.
                if (record.BlownUp && !record.repairPaid)
                {
                    record.repairPaid = ServerTrySpendSupplies(record.team, DugoutRules.Cost);

                    if (!record.repairPaid)
                    {
                        continue;
                    }
                }

                // Repair at the same rate building progresses.
                record.health = Mathf.Min(maxHealth, record.health + maxHealth * multiplier * deltaTime / buildTime);

                // Nothing is left to do for the last bit: nobody would be offered it.
                if (record.type == FortificationType.Dugout && record.health > maxHealth - 2f)
                {
                    record.health = maxHealth;
                }

                record.dirty = true;
            }
        }

        if (stale != null)
        {
            foreach (int clientId in stale)
            {
                serverActiveBuilders.Remove(clientId);
            }
        }
    }

    // Thrown supply crates (Support ammo / Medic med kit): the server record
    // exists — complete and dispensing — from the moment of the THROW, its
    // position tracking the flying box, so the AOE works mid-air. The visual
    // structure appears for clients when it lands (Finalize). One active
    // crate of each type per player; a new throw replaces it.
    public int ServerCreateThrownCrate(FortificationType type, Vector3 position, Team team, int placerClientId)
    {
        if (!IsServerStarted || !IsDeployableCrate(type))
        {
            return -1;
        }

        for (int i = serverStructures.Count - 1; i >= 0; i--)
        {
            if (serverStructures[i].placerClientId == placerClientId && serverStructures[i].type == type)
            {
                ServerRemoveStructure(serverStructures[i]);
            }
        }

        StructureRecord record = new StructureRecord
        {
            id = nextStructureId++,
            type = type,
            team = team,
            position = position,
            yaw = 0f,
            progress = 1f,
            health = GetMaxHealth(type),
            placerClientId = placerClientId,
            inFlight = true
        };

        serverStructures.Add(record);

        return record.id;
    }

    public void ServerMoveThrownCrate(int structureId, Vector3 position)
    {
        StructureRecord record = FindRecord(structureId);

        if (record != null)
        {
            record.position = position;
        }
    }

    public void ServerFinalizeThrownCrate(int structureId, Vector3 landingPosition)
    {
        StructureRecord record = FindRecord(structureId);

        if (record == null)
        {
            return;
        }

        // Out of time in mid-air: down it goes all the same.
        if (FirstSolid(landingPosition + Vector3.up * 0.2f, Vector3.down, 40f, out RaycastHit under))
        {
            landingPosition = under.point;
        }

        record.position = landingPosition;
        record.inFlight = false;
        record.settledKnown = false;
        record.terrainOffset = HeightAboveTerrain(record.type, landingPosition, 0f);
        BroadcastSpawnStructure(record);
    }

    // Engineer teardown: full supply refund for blueprints, half for
    // completed structures. A blueprint may also go from where it can be placed, and
    // by whoever put it there, whatever he is by now. Thrown crates are excluded: they cost nothing to
    // throw (so tearing one down minted free supplies) and belong to whoever
    // threw them (so an engineer could delete a teammate's ammo or med crate).
    [ServerRpc(RequireOwnership = false)]
    public void RequestDeconstruct(int structureId, NetworkConnection sender = null)
    {
        if (sender == null || sender.FirstObject == null)
        {
            return;
        }

        StructureRecord record = FindRecord(structureId);
        PlayerNetworkSetup setup = sender.FirstObject.GetComponent<PlayerNetworkSetup>();

        if (record == null || setup == null || IsDeployableCrate(record.type))
        {
            return;
        }

        PlayerNetworkHealth health = sender.FirstObject.GetComponent<PlayerNetworkHealth>();

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            return;
        }

        bool engineer = PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier > 1f;

        if (!(engineer || !record.Complete && record.placerClientId == sender.ClientId)
            || setup.AssignedTeam != record.team
            || record.type == FortificationType.Dugout && record.Complete && AnyoneDownThere(record.position, record.yaw)
            || DistanceTo(record, sender.FirstObject.transform.position + Vector3.up * WorkHeight) > (record.Complete ? buildInteractRange + 1f : maxPlaceDistance + 1.5f))
        {
            return;
        }

        int refund = record.mapPlaced || record.BlownUp && !record.repairPaid ? 0 : record.Complete ? GetCost(record.type, record.span) / 2 : GetCost(record.type, record.span);
        SyncVar<int> pool = record.team == Team.CentralPowers ? syncCentralSupplies : syncAlliedSupplies;
        pool.Value = Mathf.Min(suppliesCap, pool.Value + refund);

        Debug.Log("[Fortifications] Deconstructed " + record.type + ", refunded " + refund + " supplies.");
        ServerRemoveStructure(record);
    }

    // ---- Structure damage ----

    // Bullets no longer report structure damage directly: the shot is
    // validated in BoltActionRifle.ServerReportFire, which computes the damage
    // from the weapon profile and calls ServerDamageStructureDirect.

    // Whether a reported impact point plausibly lies on the given structure.
    public bool ServerIsPointNearStructure(int structureId, Vector3 point, float tolerance = 1.5f)
    {
        StructureRecord record = FindRecord(structureId);
        return record != null && ServerValidation.IsFinite(point) && DistanceTo(record, point) <= tolerance;
    }

    // Grenades and fire creep already run server-side (no client to validate
    // against), so they call straight through instead of going via a ServerRpc.
    public void ServerDamageStructuresInRadius(Vector3 position, float radius, float maxDamage, DamageType damageType,
        Team attackerTeam, PlayerNetworkSetup attacker = null)
    {
        if (radius <= 0f)
        {
            return;
        }

        // Copy first: ApplyStructureDamage can remove entries from
        // serverStructures mid-iteration when a hit destroys a structure.
        foreach (StructureRecord record in new List<StructureRecord>(serverStructures))
        {
            float distance = DistanceTo(record, position);

            if (distance > radius)
            {
                continue;
            }

            float falloffDamage = maxDamage * (1f - distance / radius);

            // Both halves feel a blast: together no more than the whole did.
            if (IsHalf(record.type, record.span))
            {
                falloffDamage *= 0.5f;
            }

            ApplyStructureDamage(record, falloffDamage, damageType, attackerTeam, attacker);
        }
    }

    // Melee: PlayerNetworkSetup's ServerRpc already validated range/cooldown
    // with the swinger's own authority, so this is a direct server call.
    public void ServerDamageStructureDirect(int structureId, float damage, DamageType damageType,
        Team attackerTeam, PlayerNetworkSetup attacker = null)
    {
        ApplyStructureDamage(FindRecord(structureId), damage, damageType, attackerTeam, attacker);
    }

    private void ApplyStructureDamage(StructureRecord record, float damage, DamageType damageType,
        Team attackerTeam, PlayerNetworkSetup attacker)
    {
        // Blueprints cannot be damaged (first-version rule). Non-finite damage
        // would leave the record's health NaN and the structure indestructible.
        if (record == null || !record.Complete || attackerTeam == record.team || !ServerValidation.IsFinite(damage))
        {
            return;
        }

        // Nothing harms a dugout from outside (ServerBlowUpDugout).
        if (record.type == FortificationType.Dugout)
        {
            return;
        }

        // Upper bound is only a guard against a runaway number; it must stay
        // well clear of a legitimate axe swing (2400 on sandbags).
        float multiplier = DamageRules.Multiplier(damageType, DamageRules.MadeOf(record.type)); // how much of it lands: one table for all
        float structureDamage = Mathf.Clamp(damage * multiplier, 0f, 10000f);
        record.health -= structureDamage;
        record.dirty = true;

        // Hit marker on the attacker's screen, showing the damage that
        // actually landed after the structure's resistance. Destroying a
        // structure is not flagged as a "kill" — that marker and its sound
        // mean an eliminated player.
        if (attacker != null)
        {
            attacker.ServerReportHit(structureDamage, false, false);
        }

        if (record.health <= 0f)
        {
            if (record.type == FortificationType.Mortar)
            {
                ServerMortarLost(record);
            }

            ServerRemoveStructure(record, attacker);
        }
    }

    private void ServerRemoveStructure(StructureRecord record, PlayerNetworkSetup attacker = null)
    {
        List<PlayerNetworkHealth> buried = null;

        if (record.type == FortificationType.Dugout && record.Complete)
        {
            ServerFallIn(record, attacker, out buried);
        }

        serverStructures.Remove(record);
        ServerDropWhatStoodOn(record);
        BroadcastRemoveStructure(record.id);

        if (record.type == FortificationType.Dugout)
        {
            syncDugouts.Remove(record.id);

            foreach (PlayerNetworkHealth man in buried ?? new List<PlayerNetworkHealth>())
            {
                man.ServerBury(attacker);
            }
        }
    }

    // ---- Wire and crate server effects ----

    private readonly HashSet<int> playersInWirePreviousTick = new HashSet<int>();
    private readonly HashSet<int> playersInWireCurrentTick = new HashSet<int>();

    private void ApplyWireDamage(float interval)
    {
        PlayerNetworkSetup[] players = FindObjectsByType<PlayerNetworkSetup>();

        // Speed snapshot per player — consumed only on wire ENTRY.
        Dictionary<int, float> speeds = new Dictionary<int, float>();

        foreach (PlayerNetworkSetup player in players)
        {
            int key = player.OwnerId;
            float speed = 0f;

            if (wireLastPositions.TryGetValue(key, out Vector3 lastPosition) && interval > 0.001f)
            {
                Vector3 moved = player.transform.position - lastPosition;
                moved.y = 0f;
                speed = moved.magnitude / interval;
            }

            speeds[key] = speed;
            wireLastPositions[key] = player.transform.position;
        }

        playersInWireCurrentTick.Clear();

        foreach (StructureRecord record in serverStructures)
        {
            if (!record.Complete
                || (record.type != FortificationType.LowWire && record.type != FortificationType.HighWire))
            {
                continue;
            }

            Bounds shape = ShapeOf(record.type);

            foreach (PlayerNetworkSetup player in players)
            {
                // Wire hurts enemies only; teammates are slowed but unharmed.
                if (player.AssignedTeam == record.team)
                {
                    continue;
                }

                if (HorizontalDistance(player.transform.position, record.position) > 3.5f)
                {
                    continue;
                }

                // Hurt by what he touches: the wire itself, and he is as thick
                // as his capsule. Measured from where it has settled to.
                Vector3 local = Quaternion.Euler(0f, -record.yaw, 0f) * (player.transform.position - Settled(record));

                if (local.x < shape.min.x - BodyRadius || local.x > shape.max.x + BodyRadius
                    || local.z < shape.min.z - BodyRadius || local.z > shape.max.z + BodyRadius
                    || local.y < -0.6f || local.y > shape.max.y)
                {
                    continue;
                }

                int key = player.OwnerId;

                if (playersInWireCurrentTick.Contains(key))
                {
                    continue;
                }

                PlayerNetworkHealth health = player.GetComponent<PlayerNetworkHealth>();

                if (health != null && !health.IsDead)
                {
                    playersInWireCurrentTick.Add(key);

                    // Inside the wire: flat damage — the heavy slow is the
                    // ongoing punishment.
                    float damage = wireDamagePerSecond * interval;

                    // A downed body has no entry bite (it did not run in) and
                    // takes the designer's share of the ongoing damage.
                    if (health.IsDowned)
                    {
                        damage *= Mathf.Clamp01(wireDamageToDownedMultiplier);

                        if (damage <= 0f)
                        {
                            continue;
                        }

                        health.ServerTakeHazardDamage(damage, "Barbed wire", DamageType.Wire);
                        continue;
                    }

                    // Entry bite scales with how fast you HIT the wire
                    // (measured before the slow kicks in): walking in pays
                    // the base bite, sprinting in pays up to the cap.
                    if (!playersInWirePreviousTick.Contains(key))
                    {
                        float entryMultiplier = Mathf.Clamp(speeds[key] / 1.5f, 1f, wireEntrySpeedCap);
                        damage += wireDamagePerSecond * 0.3f * entryMultiplier;
                    }

                    health.ServerTakeHazardDamage(damage, "Barbed wire", DamageType.Wire);
                }
            }
        }

        playersInWirePreviousTick.Clear();
        playersInWirePreviousTick.UnionWith(playersInWireCurrentTick);
    }

    private const float BodyRadius = 0.43f;

    // A man works at the height of his belt.
    public const float WorkHeight = 0.9f;

    // True when a completed friendly toolbox covers this structure.
    private bool HasToolboxCoverage(StructureRecord worked)
    {
        foreach (StructureRecord record in serverStructures)
        {
            if (record.Complete && record.type == FortificationType.Toolbox && record.team == worked.team
                && DistanceTo(worked, Settled(record)) <= crateEffectRadius)
            {
                return true;
            }
        }

        return false;
    }

    // A post at the bunker windows with a friendly toolbox in reach (elites, GarrisonManager), measured as the ammo and med
    // boxes are. The server's word, and what this player sees: the server is a little less strict, so that nobody
    // is refused what he was promised.
    public bool ServerToolboxAt(Vector3 feet, Team team)
    {
        foreach (StructureRecord record in serverStructures)
        {
            if (record.Complete && record.type == FortificationType.Toolbox && record.team == team
                && Vector3.Distance(feet, Settled(record)) <= crateEffectRadius + 0.3f)
            {
                return true;
            }
        }

        return false;
    }

    public bool ToolboxSeenAt(Vector3 feet, Team team)
    {
        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure != null && structure.complete && structure.type == FortificationType.Toolbox && structure.team == team
                && Vector3.Distance(feet, structure.transform.position) <= crateEffectRadius)
            {
                return true;
            }
        }

        return false;
    }

    // Toolboxes slowly mend friendly structures around them with no player
    // input — the Engineer's "set and forget" area denial support.
    private void ApplyToolboxAutoRepair(float deltaTime)
    {
        List<StructureRecord> toolboxes = null;

        foreach (StructureRecord record in serverStructures)
        {
            if (record.Complete && record.type == FortificationType.Toolbox)
            {
                (toolboxes ??= new List<StructureRecord>()).Add(record);
            }
        }

        if (toolboxes == null)
        {
            return;
        }

        foreach (StructureRecord record in serverStructures)
        {
            float maxHealth = GetMaxHealth(record.type, record.span);

            // Only completed structures are repaired; blueprints still need
            // a player with a shovel to finish them, and so does a dugout.
            if (!record.Complete || record.health >= maxHealth || record.type == FortificationType.Dugout)
            {
                continue;
            }

            foreach (StructureRecord toolbox in toolboxes)
            {
                if (toolbox == record || toolbox.team != record.team
                    || DistanceTo(record, Settled(toolbox)) > crateEffectRadius)
                {
                    continue;
                }

                record.health = Mathf.Min(maxHealth, record.health + maxHealth * toolboxAutoRepairPerSecond * deltaTime);
                record.dirty = true;
                break;
            }
        }
    }

    // Med crates tick on their own faster clock (2x rate, half heal per
    // tick) — smoother healing, same rate per second.
    private void ApplyCrateEffects(bool ammoCrates)
    {
        PlayerNetworkSetup[] players = null;
        FortificationType wantedType = ammoCrates ? FortificationType.AmmoCrate : FortificationType.MedCrate;

        foreach (StructureRecord record in serverStructures)
        {
            if (!record.Complete || record.type != wantedType)
            {
                continue;
            }

            // The garrison's men too.
            if (GarrisonManager.Instance != null)
            {
                GarrisonManager.Instance.ServerSupply(ammoCrates, record.team, Settled(record), crateEffectRadius,
                    crateEffectInterval, medHealPerTick);
            }

            players ??= FindObjectsByType<PlayerNetworkSetup>();

            foreach (PlayerNetworkSetup player in players)
            {
                // Crates settle with the terrain too (digging is allowed
                // right up against them), so measure from where it now sits.
                if (player.AssignedTeam != record.team
                    || Vector3.Distance(player.transform.position, Settled(record)) > crateEffectRadius)
                {
                    continue;
                }

                if (ammoCrates)
                {
                    BoltActionRifle rifle = player.GetComponent<BoltActionRifle>();

                    if (rifle != null)
                    {
                        rifle.ServerGrantReserveAmmo(ammoPerTick);
                    }

                    // Grenades restock at ammo boxes too, one per tick.
                    player.ServerRestockGrenade();
                }
                else
                {
                    PlayerNetworkHealth health = player.GetComponent<PlayerNetworkHealth>();

                    if (health != null)
                    {
                        health.ServerHeal(medHealPerTick);
                    }
                }
            }
        }
    }

    // ---- Replication ----

    private void SyncDirtyStructures()
    {
        foreach (StructureRecord record in serverStructures)
        {
            if (record.dirty)
            {
                record.dirty = false;
                BroadcastSyncStructure(record.id, record.progress, record.health);
            }
        }
    }

    public override void OnSpawnServer(NetworkConnection connection)
    {
        base.OnSpawnServer(connection);

        foreach (StructureRecord record in serverStructures)
        {
            // Sent when it lands, through the same observers call everyone
            // else gets; sending it now would freeze it mid-air on this client.
            if (record.inFlight)
            {
                continue;
            }

            TargetSpawnStructure(connection, record.id, record.type, record.team, record.position, record.yaw, record.span,
                record.placerClientId, record.progress, record.health, record.terrainOffset);
        }

        // Gas that lies there hurts him too: he has to see it.
        foreach (GasField field in GasField.Lying())
        {
            if (field.FromGrenade) TargetGasGrenadeLying(connection, field.Mark, field.Side, field.ThrowerId, Time.time - field.Start);
            else TargetGasLying(connection, field.Type, field.Mark, field.Ahead, field.Seed, Time.time - field.Start);
        }
    }

    // Structures are scene objects every machine builds for itself from
    // these calls. A host's client builds the server's copy too, but a
    // dedicated server has no client: without its own copy, ladders and
    // built floors did not exist there, so players standing on them looked
    // like they were flying, and walls stopped nothing on the server.
    private void BroadcastSpawnStructure(StructureRecord record)
    {
        ObserversSpawnStructure(record.id, record.type, record.team, record.position, record.yaw, record.span, record.placerClientId,
            record.progress, record.health, record.terrainOffset);

        if (!IsClientInitialized)
        {
            CreateClientStructure(record.id, record.type, record.team, record.position, record.yaw, record.span, record.placerClientId,
                record.progress, record.health, record.terrainOffset);
        }
    }

    private void BroadcastSyncStructure(int id, float progress, float health)
    {
        ObserversSyncStructure(id, progress, health);

        if (!IsClientInitialized)
        {
            SyncStructureLocal(id, progress, health);
        }
    }

    private void BroadcastStructureCompleted(int id)
    {
        ObserversStructureCompleted(id);

        if (!IsClientInitialized)
        {
            CompleteStructureLocal(id);
        }
    }

    private void BroadcastRemoveStructure(int id)
    {
        ObserversRemoveStructure(id);

        if (!IsClientInitialized)
        {
            RemoveStructureLocal(id);
        }
    }

    [ObserversRpc]
    private void ObserversSpawnStructure(int id, FortificationType type, Team team, Vector3 position, float yaw, Vector2 span,
        int placerClientId, float progress, float health, float terrainOffset)
    {
        CreateClientStructure(id, type, team, position, yaw, span, placerClientId, progress, health, terrainOffset);
    }

    // What it stood on is gone: how high it stands now.
    private void BroadcastFooting(int id, float terrainOffset)
    {
        ObserversFooting(id, terrainOffset);

        if (!IsClientInitialized)
        {
            FootingLocal(id, terrainOffset);
        }
    }

    [ObserversRpc]
    private void ObserversFooting(int id, float terrainOffset)
    {
        FootingLocal(id, terrainOffset);
    }

    private void FootingLocal(int id, float terrainOffset)
    {
        if (clientStructures.TryGetValue(id, out FortificationStructure structure) && structure != null)
        {
            structure.StandAt(terrainOffset);
        }
    }

    [TargetRpc]
    private void TargetSpawnStructure(NetworkConnection connection, int id, FortificationType type, Team team,
        Vector3 position, float yaw, Vector2 span, int placerClientId, float progress, float health, float terrainOffset)
    {
        CreateClientStructure(id, type, team, position, yaw, span, placerClientId, progress, health, terrainOffset);
    }

    [ObserversRpc]
    private void ObserversSyncStructure(int id, float progress, float health)
    {
        SyncStructureLocal(id, progress, health);
    }

    private void SyncStructureLocal(int id, float progress, float health)
    {
        if (clientStructures.TryGetValue(id, out FortificationStructure structure) && structure != null)
        {
            bool wasComplete = structure.complete;
            structure.progress = progress;
            structure.health = health;

            if (!wasComplete && progress >= 1f)
            {
                structure.SetComplete();
            }

            structure.ShowRubble();
        }
    }

    [ObserversRpc]
    private void ObserversStructureCompleted(int id)
    {
        CompleteStructureLocal(id);
    }

    private void CompleteStructureLocal(int id)
    {
        if (clientStructures.TryGetValue(id, out FortificationStructure structure) && structure != null)
        {
            structure.progress = 1f;
            structure.health = structure.maxHealth;
            structure.SetComplete();
        }
    }

    [ObserversRpc]
    private void ObserversRemoveStructure(int id)
    {
        RemoveStructureLocal(id);
    }

    private void RemoveStructureLocal(int id)
    {
        if (clientStructures.TryGetValue(id, out FortificationStructure structure))
        {
            clientStructures.Remove(id);

            if (structure != null)
            {
                Destroy(structure.gameObject);
            }
        }
    }

    // ---- Persistent world effects ----
    // Players are DESPAWNED on death (PlayerNetworkHealth.ServerRespawn), so
    // anything hosted on a player object dies with them: a grenade thrown a
    // second before dying never detonated, a lit fire patch stopped early,
    // and a supply crate still in the air was left registered and dispensing
    // forever with no visual. This manager is a scene object that never
    // despawns, so world effects outlive whoever started them.

    public Coroutine RunPersistentEffect(System.Collections.IEnumerator routine)
    {
        return routine == null ? null : StartCoroutine(routine);
    }

    [ObserversRpc]
    public void ObserversWorldGrenadeVisual(Vector3 origin, Vector3 velocity, GrenadeType grenadeType, float fuseSeconds)
    {
        if (!GrenadeVisual.Confirm(origin, fuseSeconds))
        {
            GrenadeVisual.Spawn(origin, velocity, false, grenadeType, fuseSeconds);
        }
    }

    [ObserversRpc]
    public void ObserversWorldCrateVisual(Vector3 origin, Vector3 velocity, FortificationType crateType)
    {
        if (!GrenadeVisual.ConfirmBox(origin))
        {
            GrenadeVisual.Spawn(origin, velocity, true, crateType: crateType);
        }
    }

    [ObserversRpc]
    public void ObserversWorldExplosionFx(Vector3 position, bool smoke, float blastRadius, bool large)
    {
        // A bundle grenade goes up like a mortar shell.
        if (!large || !ShellBarrage.ShowCharge(position))
        {
            ExplosionFx.Spawn(position, smoke);
        }

        if (blastRadius > 0f)
        {
            SoldierRagdoll.Blast(position, blastRadius);
        }
    }

    [ObserversRpc]
    private void ObserversWorldFlareVisual(Vector3 origin, Vector3 velocity, float burnSeconds, Team team, bool fromStrike)
    {
        if (fromStrike || !FlareVisual.Confirm(origin))
        {
            FlareVisual.Spawn(origin, velocity, burnSeconds, team != ClassSelectHud.LastKnownTeam, fromStrike);
        }
    }

    // A burning flare that keeps revealing enemies underneath it for as long
    // as it hangs, rather than spotting once and going out. Hosted here so a
    // Scout who is killed still lights the ground they fired over.
    public void ServerRunFlare(Vector3 origin, Vector3 velocity, Team spottingTeam,
        float burnSeconds, float radius, bool fromStrike = false)
    {
        if (!IsServerStarted)
        {
            return;
        }

        ObserversWorldFlareVisual(origin, velocity, burnSeconds, spottingTeam, fromStrike);
        RunPersistentEffect(ServerFlareRoutine(origin, velocity, spottingTeam, burnSeconds, radius));
    }

    private System.Collections.IEnumerator ServerFlareRoutine(Vector3 position, Vector3 velocity,
        Team spottingTeam, float burnSeconds, float radius)
    {
        float elapsed = 0f;
        float spotTimer = 0f;
        bool resting = false;

        while (elapsed < burnSeconds)
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);

            if (!resting)
            {
                resting = FlareArc.Step(ref position, ref velocity, deltaTime);
            }

            elapsed += deltaTime;
            spotTimer += deltaTime;

            // Re-spotting on a cadence keeps anyone who walks underneath
            // lit, instead of only whoever happened to be there at launch.
            if (spotTimer >= 0.5f)
            {
                spotTimer = 0f;

                foreach (PlayerNetworkSetup target in FindObjectsByType<PlayerNetworkSetup>())
                {
                    if (target.AssignedTeam == spottingTeam || target.AssignedTeam == Team.Neutral)
                    {
                        continue;
                    }

                    PlayerNetworkHealth targetHealth = target.GetComponent<PlayerNetworkHealth>();

                    if (targetHealth != null && targetHealth.IsDead)
                    {
                        continue;
                    }

                    if (Vector3.Distance(target.transform.position, position) <= radius)
                    {
                        target.ServerApplySpotted(spottingTeam);
                    }
                }

                // Garrison soldiers are spotted the same way.
                if (GarrisonManager.Instance != null)
                {
                    GarrisonManager.Instance.ServerSpotNear(position, radius, spottingTeam);
                }
            }

            yield return null;
        }
    }

    [ObserversRpc]
    public void ObserversWorldFireFx(Vector3 position, float radius, float duration, Team whose)
    {
        FireCreepFx.Spawn(position, radius, duration, whose);
    }

    // ---- Client-side visuals ----

    private void CreateClientStructure(int id, FortificationType type, Team team, Vector3 position, float yaw, Vector2 span,
        int placerClientId, float progress, float health, float terrainOffset)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("structure");
        if (clientStructures.ContainsKey(id))
        {
            return;
        }

        GameObject root = BuildVisual(type, position, Quaternion.Euler(0f, yaw, 0f), span);
        root.name = "Fortification_" + type + "_" + id;

        FortificationStructure structure = root.AddComponent<FortificationStructure>();
        structure.id = id;
        structure.type = type;
        structure.team = team;
        structure.span = span;
        structure.placedHere = InstanceFinder.IsClientStarted && InstanceFinder.ClientManager.Connection.ClientId == placerClientId;
        structure.displayName = GetDisplayName(type);
        structure.maxHealth = GetMaxHealth(type, span);
        structure.progress = progress;
        structure.health = health;
        structure.SetTerrainOffset(terrainOffset);

        // Blueprint ghosting: the placer sees their own blueprints at 50%
        // opacity, everyone else at 20%.
        bool isLocalPlacer = structure.placedHere;

        if (isLocalPlacer)
        {
            PlacedGhost.Arrived(type, position);
        }

        AddGameplayColliders(root, type, span);

        // The map's own arrive finished and were never a blueprint.
        if (progress >= 1f)
        {
            structure.SetComplete();
        }
        else
        {
            structure.InitializeAsBlueprint(isLocalPlacer ? 0.5f : 0.2f);
        }

        // The thrower sees a faint ground ring showing their crate's AOE.
        if (type == FortificationType.Mortar)
        {
            root.AddComponent<MortarGun>();
        }
        else if (isLocalPlacer && IsDeployableCrate(type))
        {
            Color ringColor;

            switch (type)
            {
                case FortificationType.AmmoCrate: ringColor = new Color(0.9f, 0.75f, 0.3f, 0.05f); break;
                case FortificationType.Toolbox: ringColor = new Color(0.5f, 0.7f, 1f, 0.05f); break;
                default: ringColor = new Color(0.35f, 0.9f, 0.45f, 0.05f); break;
            }

            AddAoeRing(root, crateEffectRadius, ringColor);
        }

        clientStructures[id] = structure;
    }

    // Flat translucent disc on the ground marking an effect radius. Visual
    // only — no collider.
    private static void AddAoeRing(GameObject parent, float radius, Color color)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "AoeRing";
        Destroy(ring.GetComponent<Collider>());

        ring.transform.SetParent(parent.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        ring.transform.localScale = new Vector3(radius * 2f, 0.005f, radius * 2f);

        ring.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default"))
        {
            color = color
        };
    }
}

// Client-side marker on every fortification. Holds replicated progress and
// health, handles the blueprint (dimmed, no collision) to completed
// (full color, colliders on) transition, and drives the build progress bar.
public class FortificationStructure : MonoBehaviour
{
    public int id;
    public FortificationType type;
    public Team team;
    public string displayName;
    public Vector2 span;        // its length and rise (FortificationManager.Stretches), or which half it is (IsHalf)
    public bool placedHere;     // by the player at this screen
    public float progress;
    public float health;
    public float maxHealth;
    public bool complete;

    // Live structures, so per-frame queries (suppression cover checks) do not
    // need a scene-wide search.
    public static readonly List<FortificationStructure> All = new List<FortificationStructure>();

    // Goes up whenever one is finished or gone.
    public static int Changes { get; private set; }

    // The same, and where.
    public static event System.Action<Vector3> Changed;

    private void Tell()
    {
        Changes++;
        Changed?.Invoke(transform.position);
    }

    // How big it is, in its own axes.
    public Bounds Shape => FortificationManager.ShapeOf(type, span);

    private readonly List<Renderer> blueprintRenderers = new List<Renderer>();
    private readonly List<Material[]> originalMaterials = new List<Material[]>();

    private void OnEnable()
    {
        All.Add(this);
        TerrainDigManager.Dug += GroundDug;
        TerrainDigManager.GroundReset += GroundChanged;
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (type == FortificationType.Dugout) FortificationManager.Dugouts.Remove(this);
        Tell();
        TerrainDigManager.Dug -= GroundDug;
        TerrainDigManager.GroundReset -= GroundChanged;
    }

    // From a point to the nearest bit of it.
    public float DistanceTo(Vector3 point)
    {
        Vector3 at = transform.InverseTransformPoint(point);
        Bounds shape = Shape;
        return BuildRules.DistanceToBox(at.x, at.y, at.z, shape.min.x, shape.min.y, shape.min.z, shape.max.x, shape.max.y, shape.max.z);
    }

    // Looked at: blueprints and wire too, which have nothing solid there.
    public bool IsOn(Ray view, out float distance)
    {
        var local = new Ray(transform.InverseTransformPoint(view.origin), transform.InverseTransformDirection(view.direction));

        if (Shape.Contains(local.origin))
        {
            distance = 0f;
            return true;
        }

        return Shape.IntersectRay(local, out distance) && distance >= 0f;
    }

    // ---- Terrain adaptation ----
    // A structure remembers how high it sat above the terrain when placed
    // (0 on the ground, ~1 for one stacked on top). When digging or an
    // explosion lowers the ground beneath it, it settles down to match so
    // nothing is left floating over a fresh crater. Purely local: every
    // client runs the same terrain, so the result matches everywhere.
    [Tooltip("Metres per second the structure settles toward the ground.")]
    public float settleSpeed = 1.5f;

    private float terrainOffset;
    private bool terrainOffsetSet;
    private bool groundChanged;
    private float targetY;
    private bool hasTargetY;

    public void SetTerrainOffset(float offset)
    {
        // Floors and roofs hold the height they were placed at; letting them
        // chase the ground is what dragged snapped floors back down. Trench
        // walls are locked on the dig limit.
        if (FortificationManager.KeepsPlacedHeight(type) || FortificationManager.LockedToDigLimit(type) || FortificationManager.NeverSettles(offset))
        {
            terrainOffsetSet = false;
            return;
        }

        terrainOffset = offset;
        terrainOffsetSet = true;

        // Snap immediately on spawn so late joiners never see a structure
        // drop into place from its original pre-dig height.
        if (TryGetTerrainSurfaceY(type, span, transform.position, transform.eulerAngles.y, out float surfaceY))
        {
            Vector3 position = transform.position;
            position.y = SettleTarget(surfaceY);
            transform.position = position;

            targetY = position.y;
            hasTargetY = true;
        }
    }

    // What it stood on has gone: down to this height over the ground.
    public void StandAt(float offset)
    {
        terrainOffset = offset;
        terrainOffsetSet = true;
        groundChanged = true;
    }

    private void GroundDug(Vector3 point, float radius)
    {
        Vector3 off = point - transform.position;
        off.y = 0f;
        groundChanged |= off.sqrMagnitude < (radius + 3f) * (radius + 3f);
    }

    private void GroundChanged()
    {
        groundChanged = true;
    }

    // Lowest terrain height under the structure's footprint. Sampling along
    // its length (not just the pivot) is what makes it "sink to the bottom":
    // one end can never be left hanging over the lip of a crater.
    public static bool TryGetTerrainSurfaceY(FortificationType type, Vector2 span, Vector3 worldPosition, float yaw, out float surfaceY)
    {
        Terrain terrain = Terrain.activeTerrain;

        if (terrain == null)
        {
            surfaceY = 0f;
            return false;
        }

        Bounds shape = FortificationManager.ShapeOf(type, span);
        bool lengthways = shape.size.z > shape.size.x;
        Vector3 along = Quaternion.Euler(0f, yaw, 0f) * (lengthways ? Vector3.forward : Vector3.right);
        float reach = BuildRules.FootingReach(lengthways ? shape.size.z : shape.size.x);
        float terrainY = terrain.transform.position.y;
        surfaceY = float.MaxValue;

        for (int i = -2; i <= 2; i++)
        {
            Vector3 sample = worldPosition + along * (i * 0.5f * reach);
            surfaceY = Mathf.Min(surfaceY, terrainY + terrain.SampleHeight(sample));
        }

        return true;
    }

    private float SettleTarget(float surfaceY)
    {
        return surfaceY + terrainOffset;
    }

    private int halfSeen = -1;

    // Every frame, from FortificationManager.
    public void Tick()
    {
        // Sandbags: is the other half there, or more on top?
        if (span.x != 0f && halfSeen != Changes && FortificationManager.IsHalf(type, span))
        {
            halfSeen = Changes;
            FortificationManager.ShowHalf(gameObject, FortificationManager.LookOf(transform.position, transform.eulerAngles.y, span));
        }

        if (!terrainOffsetSet)
        {
            return;
        }

        // The ground is felt for again only when someone has dug nearby (there
        // are 700 of these on the map); the move itself reads as a slide.
        if (groundChanged)
        {
            groundChanged = false;

            if (TryGetTerrainSurfaceY(type, span, transform.position, transform.eulerAngles.y, out float surfaceY))
            {
                targetY = SettleTarget(surfaceY);
                hasTargetY = true;
            }

            // Down from beside the other half, or level with it again.
            if (span.x != 0f) Tell();
        }

        if (!hasTargetY)
        {
            return;
        }

        // There: nothing more to do till the ground changes.
        if (Mathf.Abs(targetY - transform.position.y) < 0.005f)
        {
            hasTargetY = false;
            return;
        }

        Vector3 settled = transform.position;
        settled.y = Mathf.MoveTowards(settled.y, targetY, settleSpeed * Time.deltaTime);
        transform.position = settled;
        if (span.x != 0f && Mathf.Abs(targetY - settled.y) < 0.005f) Tell();
    }

    // Blueprint look: a genuinely transparent blue hologram of the future
    // structure (alpha 0.5 for the placer, 0.2 for everyone else). Original
    // materials are stored and restored on completion.
    public void InitializeAsBlueprint(float alpha)
    {
        Material ghost = FortificationManager.Hologram(new Color(0.5f, 0.7f, 1f, alpha));

        foreach (Renderer partRenderer in GetComponentsInChildren<Renderer>(true))
        {
            blueprintRenderers.Add(partRenderer);
            originalMaterials.Add(partRenderer.sharedMaterials);
            FortificationManager.Dress(partRenderer, ghost);
        }
    }

    public void SetComplete()
    {
        complete = true;
        progress = 1f;
        Tell();

        for (int i = 0; i < blueprintRenderers.Count; i++)
        {
            if (blueprintRenderers[i] != null && i < originalMaterials.Count)
            {
                blueprintRenderers[i].sharedMaterials = originalMaterials[i];
            }
        }

        // Supply crates never block players — their colliders stay off (the
        // AOE is a server-side distance check, no physics needed).
        if (FortificationManager.IsDeployableCrate(type))
        {
            return;
        }

        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = true;
        }

        if (type == FortificationType.Dugout)
        {
            FortificationManager.Dugouts.Add(this);
            DugoutFittings.Fit(this);
            ShowRubble();
        }
    }

    // A dugout that was blown up stays where it is, its doorway full of rubble, until it
    // has been repaired.
    public const string RubbleName = "Trench_Earth Rubble";
    private GameObject rubble;

    public bool BlownUp => type == FortificationType.Dugout && complete && health < maxHealth;

    public void ShowRubble()
    {
        if (type != FortificationType.Dugout || !complete)
        {
            return;
        }

        if (rubble == null)
        {
            // Deeper down, in the model.
            Transform part = System.Array.Find(GetComponentsInChildren<Transform>(true), t => t.name == RubbleName);
            rubble = part != null ? part.gameObject : null;
        }

        if (rubble != null && rubble.activeSelf != BlownUp)
        {
            rubble.SetActive(BlownUp);
        }
    }
}

// Duck boards are a made road: the team that laid them moves faster along
// them, the enemy gets nothing. Reads the team off the structure it sits on
// so it needs no wiring of its own.
public class DuckBoardSpeedZone : MonoBehaviour
{
    public float speedMultiplier = 1.1f;

    private FortificationStructure structure;

    private void Awake()
    {
        structure = GetComponent<FortificationStructure>();
    }

    private void OnTriggerStay(Collider other)
    {
        PlayerController controller = other.GetComponentInParent<PlayerController>();

        if (controller == null || !controller.enabled || structure == null)
        {
            return;
        }

        PlayerNetworkSetup setup = other.GetComponentInParent<PlayerNetworkSetup>();

        if (setup != null && setup.AssignedTeam == structure.team)
        {
            controller.ApplyEnvironmentSpeedBoost(speedMultiplier);
        }
    }
}

// Slows any player wading through completed wire. Damage is server-side in
// FortificationManager; this only handles the client-authoritative movement.
public class WireSlowZone : MonoBehaviour
{
    [Range(0.1f, 1f)]
    public float slowMultiplier = 0.3f;

    private void OnTriggerStay(Collider other)
    {
        PlayerController controller = other.GetComponentInParent<PlayerController>();

        if (controller != null && controller.enabled)
        {
            controller.ApplyEnvironmentSlow(slowMultiplier);
        }
    }
}
