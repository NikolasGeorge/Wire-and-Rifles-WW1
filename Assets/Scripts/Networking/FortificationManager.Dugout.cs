using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// The dugout: the Engineer's room in the ground, a way in for his side beside the
// objective's own (rules and numbers in DugoutRules). Its pivot is the sill of its door,
// z goes in. The room lies under the ground, which stays as it is; when it is finished
// its front is cut into the ground and a hole made for the stairs (TerrainDigManager),
// and when it is destroyed it all falls in. To the digging its front is a trench wall
// with a mark on it (DugoutMark): nobody digs the earth away from over the room.
public partial class FortificationManager
{
    // What each can do for its side now, for the deploy map: by the structure's id.
    private readonly SyncDictionary<int, byte> syncDugouts = new SyncDictionary<int, byte>();

    // The model keeps its own collider for the stairs and the earth, the rest is boxes.
    private static readonly Bounds DugoutShape = Box(-1.7f, -DugoutRules.Down, -0.4f, 1.7f, DugoutRules.FrontTop, DugoutRules.RoomTo + 0.3f);

    private static Bounds Box(float x, float y, float z, float toX, float toY, float toZ)
    {
        var box = new Bounds();
        box.SetMinMax(new Vector3(x, y, z), new Vector3(toX, toY, toZ));
        return box;
    }

    public static DugoutState DugoutStateOf(int id)
    {
        return Instance != null && Instance.syncDugouts.TryGetValue(id, out byte state) ? (DugoutState)state : DugoutState.BeingBuilt;
    }

    // ---- To the digging: a marked wall ----

    // The wall of its front carries this in its yaw: from it the digging knows the rest.
    private const float DugoutMark = 720f;

    public static Vector3 DugoutWall(Vector3 door, float yaw) => new Vector3(door.x, door.z, Mathf.Repeat(yaw, 360f) + DugoutMark);

    public static bool IsDugoutMark(Vector3 wall) => wall.z > DugoutMark - 1f;

    public static void InDugoutAxes(Vector3 wall, float x, float z, out float across, out float inward) => InWallAxes(wall, x, z, out across, out inward);

    // ---- Under the ground ----

    // Finished ones. Asked for very often: not looked for among all that stands.
    public static readonly List<FortificationStructure> Dugouts = new List<FortificationStructure>();

    // The terrain is over a man in there, not under him. floor: what is.
    public static bool InADugout(Vector3 at, out float floor)
    {
        floor = 0f;

        foreach (FortificationStructure structure in Dugouts)
        {
            if (structure == null || (structure.transform.position - at).sqrMagnitude > 64f)
            {
                continue;
            }

            Vector3 local = structure.transform.InverseTransformPoint(at);

            if (local.z > 0.2f && DugoutRules.IsInside(local.x, local.y, local.z, 0.2f))
            {
                floor = structure.transform.position.y + DugoutRules.Floor(local.z) + 0.05f;
                return true;
            }
        }

        return false;
    }

    // It goes in front: it may not be left out.
    private static Vector3[] WithDugouts(List<Vector3> near, Vector3 point, float reach, int most, IEnumerable<(Vector3 door, float yaw)> dugouts)
    {
        List<Vector3> all = null;

        foreach ((Vector3 door, float yaw) in dugouts)
        {
            if (HorizontalDistance(door, point) < reach + 7.5f)
            {
                (all ??= new List<Vector3>()).Add(DugoutWall(door, yaw));
            }
        }

        if (all == null)
        {
            return near == null ? null : near.GetRange(0, Mathf.Min(most, near.Count)).ToArray();
        }

        if (near != null)
        {
            all.AddRange(near.GetRange(0, Mathf.Clamp(most - all.Count, 0, near.Count)));
        }

        return all.ToArray();
    }

    private static IEnumerable<(Vector3, float)> FinishedDugouts()
    {
        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type == FortificationType.Dugout && structure.complete)
            {
                yield return (structure.transform.position, structure.transform.eulerAngles.y);
            }
        }
    }

    private IEnumerable<(Vector3, float)> ServerFinishedDugouts()
    {
        foreach (StructureRecord record in serverStructures)
        {
            if (record.type == FortificationType.Dugout && record.Complete)
            {
                yield return (record.position, record.yaw);
            }
        }
    }

    // ---- Where one may be built ----

    // From his base to the enemy's, in steps of 5 degrees. False: this map has none, and any way will do.
    public static bool TryWayToEnemy(Team team, out float yaw)
    {
        yaw = 0f;

        if (team == Team.Neutral || !TeamSpawnArea.TryGetCentre(team, out Vector3 own) || !TeamSpawnArea.TryGetCentre(AttackSecureRules.OtherTeam(team), out Vector3 enemy))
        {
            return false;
        }

        yaw = Mathf.Round(Mathf.Atan2(enemy.x - own.x, enemy.z - own.z) * Mathf.Rad2Deg / 5f) * 5f;
        return true;
    }

    private static readonly Collider[] inTheWay = new Collider[64];

    public static ObjectiveCaptureZone PointAt(Vector3 at)
    {
        foreach (ObjectiveCaptureZone zone in FindObjectsByType<ObjectiveCaptureZone>())
        {
            if (zone.TakesDugout(at))
            {
                return zone;
            }
        }

        return null;
    }

    // Asked by the blueprint and the server alike. stands: the foot of its door.
    private bool TryPlaceDugout(Vector3 at, float yaw, Team team, Vector3 feet, float room, out Vector3 stands, out string refusal)
    {
        stands = at;
        Vector3 off = at - feet;
        off.y *= 0.5f;
        TerrainDigManager dig = TerrainDigManager.Instance;

        if (off.magnitude > maxPlaceDistance + room)
        {
            refusal = "TOO FAR";
            return false;
        }

        if (TryWayToEnemy(team, out float toEnemy) && !DugoutRules.FacesEnemy(yaw, toEnemy))
        {
            refusal = "ITS DOOR HAS TO FACE THE ENEMY";
            return false;
        }

        if (dig == null || !dig.TryPlanDugout(at, yaw, out float floor, out bool ramp, out _, out float before))
        {
            refusal = "NOT ENOUGH EARTH HERE (ITS DOOR FACES THE ENEMY)";
            return false;
        }

        stands.y = floor;
        ObjectiveCaptureZone point = PointOf(stands, yaw);

        if (point == null)
        {
            refusal = "ONLY INSIDE AN OBJECTIVE";
        }
        else if (point.controllingTeam != team)
        {
            refusal = "OBJECTIVE " + point.objectiveLetter + " IS NOT YOURS";
        }
        else if (point.IsContested)
        {
            refusal = "OBJECTIVE " + point.objectiveLetter + " IS BEING FOUGHT OVER";
        }
        else if (HasDugoutAt(point, team))
        {
            refusal = "OBJECTIVE " + point.objectiveLetter + " HAS A DUGOUT";
        }
        else if (IsOnASpawn(FortificationType.Dugout, stands, yaw, default))
        {
            refusal = "TOO CLOSE TO A SPAWN POINT";
        }
        else
        {
            refusal = InItsWay(stands, yaw, team, ramp ? DugoutRules.RampLong(before, floor) + 0.7f : 0f, before);
        }

        return refusal == null;
    }

    // It always faces the same way, and trenches run as somebody has dug them: the place
    // nearest to where he points where one can go in. Looked for round about, nearest
    // first; there is none: where he points, and TryPlace says why not.
    public Vector3 NearestDugout(Vector3 wanted, float yaw, Vector3 feet, Team team)
    {
        TerrainDigManager dig = TerrainDigManager.Instance;
        Terrain terrain = Terrain.activeTerrain;

        if (dig == null || terrain == null)
        {
            return wanted;
        }

        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        bool any = false;
        Vector3 first = wanted;

        foreach (Vector2 off in LookRound)
        {
            Vector3 at = wanted + turn * new Vector3(off.x, 0f, off.y);

            if (off != Vector2.zero)
            {
                at.y = terrain.SampleHeight(at) + terrain.transform.position.y;
            }

            // The earth first: that is quickly told.
            if (!dig.TryPlanDugout(at, yaw, out _, out _, out _, out _))
            {
                continue;
            }

            if (TryPlace(FortificationType.Dugout, at, yaw, default, feet, 0f, out _, out _, team))
            {
                return at;
            }

            // Else the nearest one with the earth for it: its reason says more.
            if (!any)
            {
                any = true;
                first = at;
            }
        }

        return first;
    }

    private static readonly Vector2[] LookRound = MakeLookRound();

    private static Vector2[] MakeLookRound()
    {
        var spots = new List<Vector2>();

        for (int across = -3; across <= 3; across++)
        {
            for (int along = -10; along <= 10; along++)
            {
                spots.Add(new Vector2(across * 0.5f, along * 0.25f));
            }
        }

        spots.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
        return spots.ToArray();
    }

    private static bool HasDugoutAt(ObjectiveCaptureZone point, Team team)
    {
        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type == FortificationType.Dugout && structure.team == team && PointOf(structure.transform.position, structure.transform.eulerAngles.y) == point)
            {
                return true;
            }
        }

        return false;
    }

    // The objective a dugout stands in: its door counts.
    public static ObjectiveCaptureZone PointOf(Vector3 door, float yaw)
    {
        return PointAt(door + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 1.5f, -0.3f));
    }

    // The wall whose place its front takes: a trench wall of his own side or the map's
    // old boards, whoever they belong to, in line with it.
    private static bool TakesItsPlace(FortificationType type, bool own, Vector3 at, float wallYaw, Vector3 door, float yaw)
    {
        return (type == FortificationType.OldTrenchWall || type == FortificationType.TrenchWall && own) && HorizontalDistance(at, door) < 0.75f && Mathf.Abs(Mathf.DeltaAngle(wallYaw * 2f, yaw * 2f)) < 24f;
    }

    // What it takes up, in its own axes (y from its sill): the front and the heap over the
    // stairs, the room under the ground, and the way to the door.
    private static readonly Bounds FrontTakes = Box(-1.6f, -1.9f, 0.4f, 1.6f, 2.3f, 3.2f), RoomTakes = Box(-1.7f, -1.9f, 3f, 1.7f, 0.65f, 6f),
        WayTakes = Box(-0.7f, 0.3f, -1.55f, 0.7f, 1.9f, 0.2f);

    // Whether this would stand in it or before its door. What lies flat or hangs over a
    // man's head does not.
    private static bool Shuts(Vector3 door, float doorYaw, FortificationType type, Vector3 at, float yaw, Vector2 span)
    {
        if (Stretches(type))
        {
            return HorizontalDistance(door, at) < 14f && HangsLow(door, doorYaw, type, at, yaw, span);
        }

        return type != FortificationType.Dugout && HorizontalDistance(door, at) < 12f
            && (Meets(door, doorYaw, FrontTakes, ShapeOf(type, span), at, yaw) || Meets(door, doorYaw, RoomTakes, ShapeOf(type, span), at, yaw)
                || Meets(door, doorYaw, WayTakes, ShapeOf(type, span), at, yaw));
    }

    // A roof slants: by its underside where a man goes in and where the earth is.
    private static bool HangsLow(Vector3 door, float doorYaw, FortificationType type, Vector3 at, float yaw, Vector2 span)
    {
        Bounds shape = ShapeOf(type, span);
        Quaternion turn = Quaternion.Euler(0f, doorYaw, 0f), back = Quaternion.Euler(0f, -yaw, 0f);

        for (float x = -1.2f; x <= 1.2f; x += 0.6f)
        {
            for (float z = -0.9f; z <= 3f; z += 0.3f)
            {
                Vector3 spot = back * (door + turn * new Vector3(x, 0f, z) - at);

                if (Mathf.Abs(spot.x - shape.center.x) < shape.extents.x && spot.z > 0f && spot.z < span.x
                    && !DugoutRules.RoofClears(at.y + span.y * spot.z / span.x - 0.1f - door.y, z))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Its bags and the beam over the door carry a roof; the earth and the room do not.
    private static bool IsItsFront(FortificationStructure dugout, Collider solid)
    {
        return solid is BoxCollider && solid.bounds.max.y - dugout.transform.position.y > 1.9f && dugout.transform.InverseTransformPoint(solid.bounds.center).z < 0.5f;
    }

    // Aimed at the front of a finished one: where a roof goes on it, always over the middle
    // of the door, so that nothing of it stands before the door.
    public static bool TryTopOfDoor(Vector3 aim, out Vector3 top, out Vector3 off)
    {
        top = off = Vector3.zero;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type != FortificationType.Dugout || !structure.complete)
            {
                continue;
            }

            Vector3 at = structure.transform.InverseTransformPoint(aim);

            if (Mathf.Abs(at.x) < DugoutRules.FrontHalf + 0.05f && at.y > 1f && at.y < 3.4f && at.z > -0.7f && at.z < 1.6f)
            {
                top = structure.transform.position + Vector3.up * (DugoutRules.FrontTop + 0.04f);
                off = structure.transform.forward;
                return true;
            }
        }

        return false;
    }

    private static bool Meets(Vector3 door, float doorYaw, Bounds takes, Bounds shape, Vector3 at, float yaw)
    {
        Vector3 here = door + Quaternion.Euler(0f, doorYaw, 0f) * takes.center, there = at + Quaternion.Euler(0f, yaw, 0f) * shape.center;
        return Mathf.Abs(here.y - there.y) < takes.extents.y + shape.extents.y
            && BuildRules.Overlap(here.x, here.z, takes.extents.x, takes.extents.z, doorYaw, there.x, there.z, shape.extents.x, shape.extents.z, yaw, 0.05f);
    }

    // Of either side: nobody walls one up.
    private static bool ShutsADugout(FortificationType type, Vector3 at, float yaw, Vector2 span)
    {
        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type == FortificationType.Dugout && Shuts(structure.transform.position, structure.transform.eulerAngles.y, type, at, yaw, span))
            {
                return true;
            }
        }

        return false;
    }

    // Nothing may stand in what it takes up, or on the way down to its door (ramp: how long).
    private static string InItsWay(Vector3 door, float yaw, Team team, float ramp, float before)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Bounds way = Box(-0.8f, 0.3f, -0.15f - Mathf.Max(0.8f, ramp), 0.8f, 1.9f + before - door.y, 0.2f);

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            // Duckboards go down with the ground.
            if ((structure.transform.position - door).sqrMagnitude > 200f || IsDeployableCrate(structure.type) || structure.type == FortificationType.DuckBoards
                || TakesItsPlace(structure.type, structure.team == team, structure.transform.position, structure.transform.eulerAngles.y, door, yaw))
            {
                continue;
            }

            if (Stretches(structure.type))
            {
                if (HangsLow(door, yaw, structure.type, structure.transform.position, structure.transform.eulerAngles.y, structure.span))
                {
                    return GetDisplayName(structure.type).ToUpperInvariant() + " IN THE WAY";
                }

                continue;
            }

            foreach (Bounds takes in new[] { FrontTakes, RoomTakes, way })
            {
                if (Meets(door, yaw, takes, structure.Shape, structure.transform.position, structure.transform.eulerAngles.y))
                {
                    return GetDisplayName(structure.type).ToUpperInvariant() + " IN THE WAY";
                }
            }
        }

        // The map's own: over the stairs, under the ground where the room will be, and on the way down.
        way.min = new Vector3(way.min.x, before - door.y + 0.1f, way.min.z);
        return Stands(door, turn, Box(-1.9f, 0.3f, 0.5f, 1.9f, DugoutRules.FrontTop + 0.2f, 3.4f)) || Stands(door, turn, RoomTakes) || Stands(door, turn, way)
            ? "SOMETHING IS IN THE WAY" : null;
    }

    private static bool Stands(Vector3 door, Quaternion turn, Bounds takes)
    {
        int count = Physics.OverlapBoxNonAlloc(door + turn * takes.center, takes.extents, inTheWay, turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider solid = inTheWay[i];

            if (!(solid is TerrainCollider) && !(solid is CharacterController) && solid.GetComponentInParent<FortificationStructure>() == null
                && solid.GetComponentInParent<PlayerNetworkSetup>() == null && solid.GetComponentInParent<HealthComponent>() == null
                && solid.GetComponentInParent<GarrisonBody>() == null)
            {
                return true;
            }
        }

        return false;
    }

    // ---- Server: building it, and what is left of it ----

    // Two asked for at once: the second is not standing yet on any screen.
    private bool ServerHasDugoutAt(Vector3 door, float yaw, Team team)
    {
        ObjectiveCaptureZone point = PointOf(door, yaw);
        return serverStructures.Exists(r => r.type == FortificationType.Dugout && r.team == team && PointOf(r.position, r.yaw) == point);
    }

    // Work goes on only while the objective is theirs, and it is not finished while
    // somebody stands where its front and stairs will be.
    private static bool MayWorkOnDugout(StructureRecord record)
    {
        ObjectiveCaptureZone point = PointOf(record.position, record.yaw);
        return point != null && point.controllingTeam == record.team;
    }

    private static bool SomebodyIn(Vector3 door, float yaw)
    {
        Quaternion back = Quaternion.Euler(0f, -yaw, 0f);

        foreach (PlayerNetworkSetup player in FindObjectsByType<PlayerNetworkSetup>())
        {
            Vector3 at = back * (player.transform.position - door);

            if (Mathf.Abs(at.x) < 2.6f && at.z > -0.5f && at.z < 4f && at.y > -1f && at.y < 5f)
            {
                return true;
            }
        }

        return false;
    }

    // Finished: the wall whose place it takes goes, and the ground out of the room, on
    // every screen before the walls of it are there.
    private void ServerDigDugout(StructureRecord dugout)
    {
        foreach (StructureRecord wall in serverStructures.FindAll(r => TakesItsPlace(r.type, r.team == dugout.team, r.position, r.yaw, dugout.position, dugout.yaw)))
        {
            ServerRemoveStructure(wall);
        }

        TerrainDigManager.Instance?.ServerDigDugout(dugout.position, dugout.yaw);
    }

    // Before it is taken away: what was open is ground again, and nobody falls through.
    // Whoever was down there does not come out any more.
    private void ServerFallIn(StructureRecord dugout, PlayerNetworkSetup attacker, out List<PlayerNetworkHealth> buried)
    {
        buried = new List<PlayerNetworkHealth>();

        foreach (PlayerNetworkSetup player in FindObjectsByType<PlayerNetworkSetup>())
        {
            if (IsDownThere(dugout, player) && player.TryGetComponent(out PlayerNetworkHealth health))
            {
                buried.Add(health);
            }
        }

        TerrainDigManager.Instance?.ServerFallIn(dugout.position, dugout.yaw);
    }

    private static bool IsDownThere(StructureRecord dugout, PlayerNetworkSetup player) => IsDownThere(dugout.position, dugout.yaw, player);

    private static bool IsDownThere(Vector3 door, float yaw, PlayerNetworkSetup player)
    {
        Vector3 at = Quaternion.Euler(0f, -yaw, 0f) * (player.transform.position - door);
        return at.z > 0.35f && DugoutRules.IsInside(at.x, at.y, at.z, 0.3f);
    }

    // Nobody pulls it down on anyone.
    public static bool AnyoneDownThere(Vector3 door, float yaw)
    {
        foreach (PlayerNetworkSetup player in FindObjectsByType<PlayerNetworkSetup>())
        {
            if (IsDownThere(door, yaw, player))
            {
                return true;
            }
        }

        return false;
    }

    // ---- Server: coming in ----

    private float dugoutTimer;
    private readonly Dictionary<int, float> cameInAt = new Dictionary<int, float>();

    // A few times a second: what each can do for its side.
    private void ServerWatchDugouts()
    {
        dugoutTimer -= Time.deltaTime;

        if (dugoutTimer > 0f)
        {
            return;
        }

        dugoutTimer = 0.25f;
        PlayerNetworkSetup[] players = null;

        foreach (StructureRecord record in serverStructures)
        {
            if (record.type == FortificationType.Dugout)
            {
                players ??= FindObjectsByType<PlayerNetworkSetup>();
                byte state = (byte)ServerStateOf(record, players);

                if (!syncDugouts.TryGetValue(record.id, out byte known) || known != state)
                {
                    syncDugouts[record.id] = state;
                }
            }
        }
    }

    private DugoutState ServerStateOf(StructureRecord dugout, PlayerNetworkSetup[] players)
    {
        Quaternion turn = Quaternion.Euler(0f, dugout.yaw, 0f), back = Quaternion.Inverse(turn);
        ObjectiveCaptureZone point = PointOf(dugout.position, dugout.yaw);
        bool enemy = false;
        int inside = 0;

        foreach (PlayerNetworkSetup player in players)
        {
            PlayerNetworkHealth health = player.GetComponent<PlayerNetworkHealth>();
            bool alive = health == null || health.State == PlayerLifeState.Alive;
            Vector3 at = back * (player.transform.position - dugout.position);

            if (player.AssignedTeam != dugout.team)
            {
                enemy |= alive && player.AssignedTeam != Team.Neutral && DugoutRules.IsClose(at.x, at.y, at.z - DugoutRules.RoomFrom);
            }
            else if ((health == null || !health.IsDead) && DugoutRules.IsInside(at.x, at.y, at.z))
            {
                inside++;
            }
        }

        Vector3 middle = dugout.position + turn * new Vector3(0f, 0.1f - DugoutRules.Down, 4.3f);
        bool foul = GasField.At(middle) > 0.05f || FireField.At(middle, 1.5f, 10f);
        return DugoutRules.StateOf(dugout.Complete, dugout.BlownUp, point != null && point.controllingTeam == dugout.team, enemy, foul, inside);
    }

    // A place in it for one more man of that side. False: why not.
    public bool ServerTryComeIn(int id, Team team, out Vector3 feet, out float yaw, out DugoutState state)
    {
        feet = Vector3.zero;
        yaw = 0f;
        state = DugoutState.PointLost;
        StructureRecord dugout = FindRecord(id);

        if (dugout == null || dugout.type != FortificationType.Dugout || dugout.team != team)
        {
            return false;
        }

        // Not as it was a moment ago: as it is.
        state = ServerStateOf(dugout, FindObjectsByType<PlayerNetworkSetup>());

        if (state != DugoutState.Open)
        {
            return false;
        }

        state = DugoutState.Full;

        if (cameInAt.TryGetValue(id, out float last) && Time.time - last < DugoutRules.SecondsBetween)
        {
            return false;
        }

        Quaternion turn = Quaternion.Euler(0f, dugout.yaw, 0f);

        for (int i = 0; i < DugoutRules.MostInside; i++)
        {
            DugoutRules.Spot(i, out float x, out float z);
            Vector3 spot = dugout.position + turn * new Vector3(x, 0.12f - DugoutRules.Down, z);

            if (!Physics.CheckCapsule(spot + Vector3.up * 0.45f, spot + Vector3.up * 1.4f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                feet = spot;
                yaw = Mathf.Repeat(dugout.yaw + 180f, 360f);
                cameInAt[id] = Time.time;
                state = DugoutState.Open;
                return true;
            }
        }

        return false;
    }

    // The one thing that harms it: an enemy's grenade that has gone off in it. True: its
    // doorway has come down, and whoever was in there is dead. It stays, and all that was
    // built round it, to be repaired (AdvanceBuilders).
    public bool ServerBlowUpDugout(Vector3 at, GrenadeType grenade, Team attackerTeam, PlayerNetworkSetup attacker)
    {
        StructureRecord dugout = serverStructures.Find(record =>
        {
            Vector3 local = Quaternion.Euler(0f, -record.yaw, 0f) * (at - record.position);
            return record.type == FortificationType.Dugout && record.Complete && !record.BlownUp && record.team != attackerTeam && DugoutRules.IsBlownUpBy(grenade, local.x, local.y, local.z);
        });

        if (dugout == null)
        {
            return false;
        }

        if (attacker != null)
        {
            attacker.ServerReportHit(DugoutRules.Health, false, false);
        }

        dugout.health = 0f;
        dugout.repairPaid = false;
        dugout.dirty = false;
        BroadcastSyncStructure(dugout.id, dugout.progress, dugout.health);
        syncDugouts[dugout.id] = (byte)DugoutState.BlownUp;
        ObserversDugoutBlownUp(dugout.position, dugout.yaw);

        foreach (PlayerNetworkSetup player in FindObjectsByType<PlayerNetworkSetup>())
        {
            Vector3 local = Quaternion.Euler(0f, -dugout.yaw, 0f) * (player.transform.position - dugout.position);

            if (DugoutRules.IsBuried(local.x, local.y, local.z) && player.TryGetComponent(out PlayerNetworkHealth health))
            {
                health.ServerBury(attacker);
            }
        }

        return true;
    }

    // Out of its door, for those who stand outside: the grenade itself went off under the ground.
    [ObserversRpc]
    private void ObserversDugoutBlownUp(Vector3 door, float yaw)
    {
        if (!FrontAmbience.Headless)
        {
            ExplosionFx.Spawn(door + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.7f, -0.35f), false);
        }
    }

    private void ServerForgetDugouts()
    {
        cameInAt.Clear();

        if (syncDugouts.Count > 0 && IsServerStarted)
        {
            syncDugouts.Clear();
        }
    }
}
