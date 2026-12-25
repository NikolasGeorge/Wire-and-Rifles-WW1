using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// Spawns a player object for a connection once it has picked a class.
// Replaces Fish-Net's automatic PlayerSpawner so class selection can gate
// spawning both on join and after death. That component must not be in the scene
// at all: it hooks in from Awake, so it spawns bodies even when switched off.
public class ClassSpawnManager : NetworkBehaviour
{
    public static ClassSpawnManager Instance { get; private set; }

    public NetworkObject playerPrefab;

    [Header("Team Balance")]
    [Tooltip("Largest head-count gap a team pick may create. A pick (or a CHANGE TEAM) that would push the gap past this " +
        "is refused and the player stays on, or is put on, the smaller team. Negative disables balancing.")]
    public int maxTeamImbalance = 2;

    [Header("Objective Spawns")]
    [Tooltip("Radius of the ring around an objective that players spawn on.")]
    public float objectiveSpawnRingRadius = 2.5f;

    // Team per connection, stable across deaths. Assigned alternately on the
    // first spawn request.
    private readonly Dictionary<int, Team> teamAssignments = new Dictionary<int, Team>();
    private int teamAssignCounter;

    private static readonly RaycastHit[] groundHits = new RaycastHit[8];

    private void Awake()
    {
        Instance = this;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        if (ServerManager != null)
        {
            ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        }

        teamAssignments.Clear();
    }

    // Players who leave stop counting toward their team's size.
    private void OnRemoteConnectionState(NetworkConnection connection, FishNet.Transporting.RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == FishNet.Transporting.RemoteConnectionState.Stopped)
        {
            teamAssignments.Remove(connection.ClientId);

            if (FortificationManager.Instance != null)
            {
                FortificationManager.Instance.ServerForgetCaller(connection.ClientId);
            }
        }
    }

    private int CountTeam(Team team, int excludeClientId)
    {
        int count = 0;

        foreach (KeyValuePair<int, Team> entry in teamAssignments)
        {
            if (entry.Key != excludeClientId && entry.Value == team)
            {
                count++;
            }
        }

        return count;
    }

    private static Team OtherTeam(Team team)
    {
        return team == Team.AlliedPowers ? Team.CentralPowers : Team.AlliedPowers;
    }

    // Picks the team a spawn request actually gets: the requested one when
    // it keeps the teams within maxTeamImbalance, otherwise the player's
    // current team, otherwise whichever team is smaller.
    private Team ResolveTeam(int clientId, Team requestedTeam)
    {
        bool hasCurrent = teamAssignments.TryGetValue(clientId, out Team current);
        bool validRequest = requestedTeam == Team.AlliedPowers || requestedTeam == Team.CentralPowers;

        if (!validRequest)
        {
            if (hasCurrent)
            {
                return current;
            }

            Team alternate = teamAssignCounter % 2 == 0 ? Team.AlliedPowers : Team.CentralPowers;
            teamAssignCounter++;
            requestedTeam = alternate;
        }

        if (TeamBalanceRules.CanJoin(CountTeam(requestedTeam, clientId), CountTeam(OtherTeam(requestedTeam), clientId),
            maxTeamImbalance))
        {
            return requestedTeam;
        }

        if (hasCurrent)
        {
            return current;
        }

        return OtherTeam(requestedTeam);
    }

    // He comes in looking to the nearest objective.
    private static bool TryFaceObjective(Vector3 from, Team team, out float yaw)
    {
        List<ObjectiveCaptureZone> zones = GetZonesSortedByLetter();
        var points = new FacingPoint[zones.Count];

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 at = zones[i].transform.position;
            Bounds bounds = zones[i].TryGetComponent(out Collider zone) ? zone.bounds : new Bounds(at, Vector3.one);
            points[i] = new FacingPoint
            {
                X = at.x, Z = at.z, ToTake = zones[i].controllingTeam != team && zones[i].CanBeTakenBy(team),
                Inside = bounds.SqrDistance(new Vector3(from.x, bounds.center.y, from.z)) < 25f
            };
        }

        int pick = SpawnFacingRules.Pick(points, from.x, from.z);
        yaw = pick >= 0 ? SpawnFacingRules.Yaw(from.x, from.z, points[pick].X, points[pick].Z) : 0f;
        return pick >= 0;
    }

    // A base has few points and a round starts for a whole side at once: one
    // where nobody stands, else free ground a step or two beside one, on the
    // same floor and not on the other side of a wall.
    private static bool TryFindBaseSpawn(Team team, out Vector3 position, out float yaw)
    {
        List<Transform> points = TeamSpawnArea.GetSpawnPoints(team);
        position = Vector3.zero;
        yaw = 0f;

        if (points.Count == 0)
        {
            return false;
        }

        int start = Random.Range(0, points.Count);

        for (float away = 0f; away <= 3f; away += 1f)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Transform point = points[(start + i) % points.Count];

                // The base points sit at y 0.1 but the ground there is about
                // 1 m up, and a player that starts inside a terrain collider
                // can drop straight through the world.
                Vector3 floor = TryFindGround(point.position, out Vector3 ground) ? ground : point.position;

                if (away == 0f && i == 0)
                {
                    position = floor; // if nothing at all is free
                    yaw = point.eulerAngles.y;
                }

                for (int step = 0; step < (away == 0f ? 1 : 8); step++)
                {
                    Vector3 spot = floor;

                    if (away > 0f)
                    {
                        Vector3 aside = Quaternion.Euler(0f, step * 45f, 0f) * Vector3.forward * away;

                        if (!TryFindGround(floor + aside, out spot) || Mathf.Abs(spot.y - floor.y) > 0.5f
                            || !ServerValidation.HasLineOfSight(floor + Vector3.up * 1.2f, spot + Vector3.up * 1.2f))
                        {
                            continue;
                        }
                    }

                    if (HasRoom(spot))
                    {
                        position = spot;
                        yaw = point.eulerAngles.y;
                        return true;
                    }
                }
            }
        }

        return true;
    }

    private static bool HasRoom(Vector3 ground)
    {
        return !Physics.CheckCapsule(ground + Vector3.up * 0.45f, ground + Vector3.up * 1.6f, 0.35f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // One of the objective's own spawn points for the team if it has any,
    // otherwise a spot on the ring around it; either way with ground under it
    // and room for a standing player. Falls back to the last candidate if
    // every attempt is blocked.
    private Vector3 FindObjectiveSpawnPosition(ObjectiveCaptureZone zone, Team team)
    {
        Transform[] points = zone.SpawnPointsFor(team);
        int pointCount = 0;

        if (points != null)
        {
            foreach (Transform point in points)
            {
                if (point != null) pointCount++;
            }
        }

        if (pointCount > 0)
        {
            Vector3 last = Vector3.zero;
            int start = Random.Range(0, points.Length);

            for (int i = 0; i < points.Length; i++)
            {
                Transform point = points[(start + i) % points.Length];

                if (point == null || !TryFindGround(point.position, out Vector3 ground))
                {
                    continue;
                }

                last = ground;

                if (HasRoom(ground))
                {
                    return ground;
                }
            }

            if (last != Vector3.zero)
            {
                return last;
            }
        }

        Vector3 center = zone.transform.position;
        Vector3 fallback = center + Vector3.up * 0.5f;

        for (int attempt = 0; attempt < 8; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 ringPoint = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * objectiveSpawnRingRadius;

            if (!TryFindGround(ringPoint, out Vector3 ground))
            {
                continue;
            }

            fallback = ground;

            if (HasRoom(ground))
            {
                return ground;
            }
        }

        return fallback;
    }

    // First walkable surface below the point. Cast from just above it first,
    // so a roof or overhang over the objective is never picked; only if that
    // finds nothing (the point sits below the terrain) retry from higher up.
    // Players are ignored, so a crowd on the point never becomes the floor.
    // Ground under (or up to 6 m above) a point, ignoring players. Used so a
    // spawn point placed slightly inside the terrain never starts a player
    // underground.
    public static bool TryFindGround(Vector3 point, out Vector3 ground)
    {
        return TryFindGroundFrom(point, 1.5f, out ground) || TryFindGroundFrom(point, 6f, out ground);
    }

    private static bool TryFindGroundFrom(Vector3 point, float startHeight, out Vector3 ground)
    {
        ground = point;

        int count = Physics.RaycastNonAlloc(point + Vector3.up * startHeight, Vector3.down, groundHits, startHeight + 10f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = groundHits[i].collider;

            if (hitCollider == null || hitCollider.GetComponentInParent<CharacterController>() != null
                || hitCollider.GetComponentInParent<PlayerNetworkHealth>() != null)
            {
                continue;
            }

            if (groundHits[i].distance < bestDistance)
            {
                bestDistance = groundHits[i].distance;
                ground = groundHits[i].point + Vector3.up * 0.05f;
                found = true;
            }
        }

        return found;
    }

    // Zones in HUD order (sorted by letter), shared with the spawn-select UI.
    public static List<ObjectiveCaptureZone> GetZonesSortedByLetter()
    {
        List<ObjectiveCaptureZone> zones = new List<ObjectiveCaptureZone>(
            FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include));

        zones.Sort((a, b) => string.CompareOrdinal(a.objectiveLetter, b.objectiveLetter));

        return zones;
    }

    // requestedTeam: the player's own pick from the join screen; Neutral
    // falls back to the alternating auto-assignment.
    // weaponIndex indexes the class's options on his side (PlayerClasses.Options; validated server-side).
    // spawnObjectiveIndex: -1 spawns at the team base; otherwise an index
    // into GetZonesSortedByLetter(), valid only while that team owns the zone.
    [ServerRpc(RequireOwnership = false)]
    public void RequestSpawn(Team requestedTeam, PlayerClass playerClass, int weaponIndex,
        GrenadeType grenade, EquipmentType equipment1, EquipmentType equipment2, DigTool digTool,
        int spawnObjectiveIndex, int dugout, NetworkConnection sender = null)
    {
        if (sender == null || playerPrefab == null)
        {
            return;
        }

        // Already has a live player.
        if (sender.FirstObject != null)
        {
            return;
        }

        // Spawning follows the round: open in warmup and live play, closed
        // during the pre-round countdown (ready players spawn themselves when
        // it ends, so both teams go in together) and once the round is decided.
        if (!TeamTicketManager.SpawnAllowed)
        {
            return;
        }

        Team team = ResolveTeam(sender.ClientId, requestedTeam);
        teamAssignments[sender.ClientId] = team;

        Vector3 position = Vector3.zero;
        Quaternion rotation = Quaternion.identity;
        bool inDugout = false, positioned = TestRange.TryGetSpawn(out Vector3 range, out Quaternion alongRange);

        if (positioned)
        {
            (position, rotation) = (range, alongRange);
        }

        // Through a dugout he has picked, or not at all: he stays on the deploy screen
        // and is told why, rather than finding himself at the base.
        if (!positioned && dugout >= 0 && FortificationManager.Instance != null)
        {
            if (!FortificationManager.Instance.ServerTryComeIn(dugout, team, out position, out float toDoor, out DugoutState state))
            {
                TargetDugoutShut(sender, dugout, state);
                return;
            }

            rotation = Quaternion.Euler(0f, toDoor, 0f);
            positioned = inDugout = true;
        }

        if (!positioned && spawnObjectiveIndex >= 0)
        {
            List<ObjectiveCaptureZone> zones = GetZonesSortedByLetter();

            // A point under attack (contested, or still being taken back)
            // falls back to the team base rather than dropping a player into
            // the fight.
            if (spawnObjectiveIndex < zones.Count && zones[spawnObjectiveIndex].IsSpawnableFor(team))
            {
                position = FindObjectiveSpawnPosition(zones[spawnObjectiveIndex], team);
                positioned = true;
            }
        }

        if (!positioned && TryFindBaseSpawn(team, out Vector3 basePosition, out float baseYaw))
        {
            position = basePosition;
            rotation = Quaternion.Euler(0f, baseYaw, 0f);
        }

        if (!inDugout && !TestRange.On && TryFaceObjective(position, team, out float yaw))
        {
            rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        NetworkObject instance = Instantiate(playerPrefab, position, rotation);

        PlayerNetworkSetup setup = instance.GetComponent<PlayerNetworkSetup>();

        if (setup != null)
        {
            setup.pendingTeam = team;
            setup.pendingClass = playerClass;

            WeaponId[] options = PlayerClasses.Options(playerClass, team);
            int clampedIndex = options != null && options.Length > 0
                ? Mathf.Clamp(weaponIndex, 0, options.Length - 1)
                : -1;
            setup.pendingWeapon = clampedIndex >= 0 ? options[clampedIndex] : WeaponId.BoltAction;

            // Grenade and equipment: only what the class may have.
            LoadoutSelection sanitized = LoadoutData.Sanitize(playerClass, new LoadoutSelection
            {
                weaponIndex = clampedIndex,
                grenade = grenade,
                equipment1 = equipment1,
                equipment2 = equipment2,
                digTool = digTool
            });

            setup.pendingGrenade = sanitized.grenade;
            setup.pendingEquipment1 = sanitized.equipment1;
            setup.pendingEquipment2 = sanitized.equipment2;
            setup.pendingDigTool = sanitized.digTool;
        }

        ServerManager.Spawn(instance, sender);
    }

#if DEVELOPMENT_BUILD
    // CrowdTest: a soldier nobody plays.
    public PlayerNetworkSetup ServerStandIn(Team team, PlayerClass playerClass, Vector3 position) => ServerPutIn(team, playerClass, position, Quaternion.identity);
#endif

    // Whom the server puts in by itself, with the usual kit of his class: a soldier nobody
    // plays, or somebody's (TestRange).
    public PlayerNetworkSetup ServerPutIn(Team team, PlayerClass playerClass, Vector3 position, Quaternion rotation, NetworkConnection owner = null, string name = null)
    {
        NetworkObject instance = Instantiate(playerPrefab, position, rotation);
        PlayerNetworkSetup setup = instance.GetComponent<PlayerNetworkSetup>();
        LoadoutSelection kit = LoadoutData.Sanitize(playerClass, new LoadoutSelection());
        WeaponId[] options = PlayerClasses.Options(playerClass, team);
        setup.pendingTeam = team;
        setup.pendingClass = playerClass;
        setup.pendingWeapon = options != null && options.Length > 0 ? options[0] : WeaponId.BoltAction;
        setup.pendingGrenade = kit.grenade;
        setup.pendingEquipment1 = kit.equipment1;
        setup.pendingEquipment2 = kit.equipment2;
        setup.pendingDigTool = kit.digTool;
        setup.pendingName = name;
        if (owner != null) teamAssignments[owner.ClientId] = team;
        ServerManager.Spawn(instance, owner);
        return setup;
    }

    [TargetRpc]
    private void TargetDugoutShut(NetworkConnection connection, int dugout, DugoutState state)
    {
        ClassSelectHud.DugoutShut(dugout, state);
    }
}
