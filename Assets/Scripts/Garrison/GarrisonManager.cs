using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Garrison posts: stationary soldiers at the bunker windows who defend
// their own side. They never move, so there is no pathfinding: each one
// turns within his window, picks the nearest enemy he can see, waits a
// moment, then fires with "ok" accuracy (GarrisonRules). Killed soldiers
// stay down until a teammate mans the post again (hold the interact key,
// paid from team supplies). Every round starts fully manned; in Attack and
// Secure only the defenders' posts.
//
// The server runs them; clients get each post's state (SyncList), who it is
// aiming at and every shot (RPCs). The soldiers on clients are plain local
// objects (GarrisonSoldierView), not NetworkObjects: weapons that hit one
// report its post index (GarrisonBody). Built with the map by
// Tools > Wire and Warfare > Build Western Front Map ("Garrison (generated)",
// posts are its children).
public class GarrisonManager : NetworkBehaviour
{
    public enum PostState : byte
    {
        Empty = 0,   // not in play this round (no one there)
        Manned = 1,
        Dead = 2     // killed: his body lies there until the post is manned again
    }

    public static GarrisonManager Instance { get; private set; }

    [Header("Soldiers")]
    [Tooltip("Off: no garrison at all.")]
    public bool garrisonEnabled = true;

    [Tooltip("Spreads every soldier's aim: 1 = as tuned, 1.5 = worse, 0.7 = better.")]
    public float accuracyScale = 1f;

    [Tooltip("Scales the damage of their rounds (1 = the same rifle and LMG players carry).")]
    public float damageScale = 1f;

    [Header("Manning (team supplies)")]
    public int rifleManCost = 40;
    public int lmgManCost = 60;

    [Header("Look (set by the map builder)")]
    [Tooltip("Player prefab: the soldier animator, avatar, rifle sound and effects come from it.")]
    public GameObject playerPrefab;

    private readonly SyncList<byte> syncStates = new SyncList<byte>();

    private GarrisonPost[] posts;
    private GarrisonSoldierView[] views;
    private Transform viewRoot;

    public RuntimeAnimatorController SoldierController { get; private set; }
    public Avatar SoldierAvatar { get; private set; }
    private AudioClip fireSound;
    private float fireSoundVolume = 1f;
    private GameObject muzzleFlashPrefab;
    private GameObject bulletImpactPrefab;

    // Treated like players: the player's eye heights and crouch drop at the
    // window, the same flare spotting and the same enemy colour boost.
    public float StandEye { get; private set; } = GarrisonRules.PlayerStandEye;
    public float CrouchEye { get; private set; } = GarrisonRules.PlayerCrouchEye;
    public float CrouchDrop { get; private set; } = GarrisonRules.PlayerStandEye - GarrisonRules.PlayerCrouchEye;
    public PlayerNetworkSetup Contrast { get; private set; }
    private float spotDuration = 8f;

    public int PostCount => posts != null ? posts.Length : 0;

    public PostState StateOf(int post)
    {
        return post >= 0 && post < syncStates.Count ? (PostState)syncStates[post] : PostState.Empty;
    }

    public GarrisonPost PostAt(int post)
    {
        return posts != null && post >= 0 && post < posts.Length ? posts[post] : null;
    }

    private void Awake()
    {
        Instance = this;
        posts = GetComponentsInChildren<GarrisonPost>(true);

        if (posts.Length > 255)
        {
            Debug.LogWarning("[Garrison] " + posts.Length + " posts; only the first 255 are used.");
            System.Array.Resize(ref posts, 255);
        }

        if (playerPrefab != null)
        {
            PlayerNetworkSetup setup = playerPrefab.GetComponent<PlayerNetworkSetup>();
            BoltActionRifle rifle = playerPrefab.GetComponent<BoltActionRifle>();

            if (setup != null)
            {
                SoldierController = setup.soldierAnimatorController;
                SoldierAvatar = setup.soldierAvatar;
                spotDuration = setup.spotDuration;
                Contrast = setup.boostEnemyContrast ? setup : null;
            }

            ReadPlayerHeights();

            if (rifle != null)
            {
                muzzleFlashPrefab = rifle.muzzleFlashPrefab;
                bulletImpactPrefab = rifle.bulletImpactPrefab;

                if (rifle.weaponData != null)
                {
                    fireSound = rifle.weaponData.fireSound;
                    fireSoundVolume = rifle.weaponData.fireSoundVolume;
                }
            }
        }
    }

    // The player's eye standing and crouched (camera height; crouching
    // takes crouchHeightMultiplier off the capsule, as PlayerController
    // does), then every post stands or crouches as a player would there.
    private void ReadPlayerHeights()
    {
        PlayerController controller = playerPrefab.GetComponent<PlayerController>();
        CharacterController capsule = playerPrefab.GetComponent<CharacterController>();
        Camera eye = playerPrefab.GetComponentInChildren<Camera>(true);

        if (eye != null)
        {
            StandEye = eye.transform.position.y - playerPrefab.transform.position.y;
        }

        if (controller != null && capsule != null)
        {
            float drop = capsule.height * (1f - controller.crouchHeightMultiplier);
            CrouchEye = StandEye - drop;
            CrouchDrop = Mathf.Clamp(drop, 0.2f, 0.7f);   // as SoldierAnimationDriver works it out for players
        }

        foreach (GarrisonPost post in posts)
        {
            post.ApplyStance(StandEye, CrouchEye);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (viewRoot != null)
        {
            Destroy(viewRoot.gameObject);
        }
    }

    // ===================================================================
    // Server
    // ===================================================================

    private sealed class ServerPost
    {
        public bool active;
        public float health;
        public PlayerNetworkHealth target;
        public Vector3 targetLastPosition;
        public float targetSpeed;
        public float nextScanAt;
        public float nextShotAt;
        public int shotsAtTarget;
        public int burstLeft;

        // Turning to a flanker (GarrisonRules.FlankNoticeSeconds): degrees
        // from his window's facing, now and where he is turning to.
        public float turn;
        public float turnGoal;
        public float sentTurnGoal;
        public PlayerNetworkHealth flanker;
        public float flankerSince;
        public float lastThreatAt;

        // Return fire (GarrisonRules.AddSuppression): 0..1.
        public float suppression;
        public float nextFlinchAt;

        // A friendly ammo box was in reach until then.
        public float suppliedUntil;

        // Alight from an incendiary (ServerIgniteNear).
        public float burnUntil;
        public float burnDps;
        public float nextBurnAt;
        public float nextBurnShowAt;
        public Team burnTeam;
        public System.Action<float, bool> burnReport;
    }

    private ServerPost[] server;
    private bool pendingManning;
    private float nextActiveCheck;
    private readonly List<(PlayerNetworkHealth health, PlayerNetworkSetup setup)> candidates =
        new List<(PlayerNetworkHealth, PlayerNetworkSetup)>();
    private float nextCandidateRefresh;
    private readonly List<(int index, float score)> ranked = new List<(int, float)>();
    private static readonly RaycastHit[] shotHits = new RaycastHit[24];
    private readonly Dictionary<int, (int post, float time)> manStarts = new Dictionary<int, (int, float)>();

    private const float ScanInterval = 0.35f;
    private const int MaxSightChecksPerScan = 4;
    private const int MaxFlankChecksPerScan = 2;
    private static readonly float[] AimHeights = { GarrisonRules.ChestHeight, 1.55f, 0.9f };

    public override void OnStartServer()
    {
        base.OnStartServer();

        server = new ServerPost[posts.Length];
        syncStates.Clear();

        for (int i = 0; i < posts.Length; i++)
        {
            server[i] = new ServerPost();
            syncStates.Add((byte)PostState.Empty);
        }

        pendingManning = true;
        Debug.Log("[Garrison] " + posts.Length + " posts.");
    }

    // Flares (FortificationManager.ServerFlareRoutine): enemy soldiers under
    // a burning flare are spotted like players. The flare re-spots every
    // half second; a post is only sent again once half its time has run.
    private float[] serverSpottedUntil;

    public void ServerSpotNear(Vector3 position, float radius, Team spottingTeam)
    {
        if (!IsServerInitialized || server == null || spottingTeam == Team.Neutral)
        {
            return;
        }

        if (serverSpottedUntil == null || serverSpottedUntil.Length != posts.Length)
        {
            serverSpottedUntil = new float[posts.Length];
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if (StateOf(i) != PostState.Manned || posts[i].team == spottingTeam
                || Vector3.Distance(posts[i].transform.position, position) > radius
                || serverSpottedUntil[i] - Time.time > spotDuration * 0.5f)
            {
                continue;
            }

            serverSpottedUntil[i] = Time.time + spotDuration;
            ObserversSpotted((byte)i, spottingTeam);
        }
    }

    // Round reset (TeamTicketManager.ServerResetWorld): every post in play
    // is manned again on the next frame, once the round's game mode and
    // attacker are set.
    public void ServerResetForNewMatch()
    {
        if (!IsServerInitialized)
        {
            return;
        }

        StopAllCoroutines();
        manStarts.Clear();
        serverSpottedUntil = null;
        pendingManning = true;
    }

    private void Update()
    {
        if (NetworkObject == null)
        {
            return;
        }

        if (IsServerInitialized && server != null)
        {
            ServerTick();
        }

        if (IsClientInitialized)
        {
            ClientTick();
        }
    }

    private bool ServerPostActive(int i)
    {
        TeamTicketManager tickets = TeamTicketManager.Instance;
        bool attackRound = tickets != null && tickets.IsAttackRound;
        Team attacker = tickets != null ? tickets.Attacker : Team.Neutral;
        return garrisonEnabled && GarrisonRules.PostActive(posts[i].team, attackRound, attacker);
    }

    private void ServerTick()
    {
        float now = Time.time;

        if (pendingManning)
        {
            pendingManning = false;
            int manned = 0;

            for (int i = 0; i < posts.Length; i++)
            {
                server[i].active = ServerPostActive(i);
                ServerSetState(i, server[i].active ? PostState.Manned : PostState.Empty);
                manned += server[i].active ? 1 : 0;
            }

            nextActiveCheck = now + 1f;
            Debug.Log("[Garrison] Round start: " + manned + " of " + posts.Length + " posts manned.");
        }
        else if (now >= nextActiveCheck)
        {
            // The mode can change without a reset (warmup): follow it.
            nextActiveCheck = now + 1f;

            for (int i = 0; i < posts.Length; i++)
            {
                bool active = ServerPostActive(i);

                if (active == server[i].active)
                {
                    continue;
                }

                server[i].active = active;
                ServerSetState(i, active ? PostState.Manned : PostState.Empty);
            }
        }

        TeamTicketManager tickets = TeamTicketManager.Instance;
        bool fighting = tickets == null || GarrisonRules.PhaseFires(tickets.CurrentPhase);

        if (now >= nextCandidateRefresh)
        {
            nextCandidateRefresh = now + 1f;
            candidates.Clear();

            foreach (PlayerNetworkHealth health in FindObjectsByType<PlayerNetworkHealth>())
            {
                PlayerNetworkSetup setup = health.GetComponent<PlayerNetworkSetup>();

                if (setup != null)
                {
                    candidates.Add((health, setup));
                }
            }
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned)
            {
                continue;
            }

            if (now < server[i].burnUntil && now >= server[i].nextBurnAt)
            {
                ServerBurn(i, now);

                if ((PostState)syncStates[i] != PostState.Manned)
                {
                    continue;
                }
            }

            if (!fighting)
            {
                ServerSetTarget(i, null);
                continue;
            }

            ServerThink(i, now);
        }
    }

    private void ServerSetState(int i, PostState state)
    {
        ServerPost s = server[i];
        s.health = GarrisonRules.Health;
        s.target = null;
        s.shotsAtTarget = 0;
        s.burstLeft = 0;
        s.nextShotAt = 0f;
        s.nextScanAt = Time.time + Random.Range(0f, ScanInterval);
        s.turn = 0f;
        s.turnGoal = 0f;
        s.flanker = null;
        s.suppression = 0f;
        s.burnUntil = 0f;
        s.burnReport = null;

        // Back to his window on clients too (a round reset keeps the state
        // Manned, so the views would not reset themselves).
        if (s.sentTurnGoal != 0f)
        {
            s.sentTurnGoal = 0f;
            ObserversTurn((byte)i, 0);
        }

        if (syncStates[i] != (byte)state)
        {
            syncStates[i] = (byte)state;
        }
    }

    private void ServerSetTarget(int i, PlayerNetworkHealth target)
    {
        ServerPost s = server[i];

        if (s.target == target)
        {
            return;
        }

        s.target = target;
        s.shotsAtTarget = 0;
        s.burstLeft = 0;

        if (target != null)
        {
            s.targetLastPosition = target.transform.position;
            s.targetSpeed = 0f;
            float distance = Vector3.Distance(posts[i].Eye, target.transform.position);
            s.nextShotAt = Mathf.Max(s.nextShotAt, Time.time + GarrisonRules.ReactionSeconds(posts[i].role, distance));
        }

        ObserversAim((byte)i, target != null ? target.NetworkObject : null);
    }

    private void ServerThink(int i, float now)
    {
        ServerPost s = server[i];
        GarrisonPost post = posts[i];

        if (now >= s.nextScanAt)
        {
            float elapsed = ScanInterval + (now - s.nextScanAt);
            s.nextScanAt = now + ScanInterval;

            if (s.target != null)
            {
                Vector3 position = s.target.transform.position;
                s.targetSpeed = Vector3.Distance(position, s.targetLastPosition) / Mathf.Max(0.05f, elapsed);
                s.targetLastPosition = position;
            }

            PlayerNetworkHealth found = ServerFindTarget(post, s, out PlayerNetworkHealth flanker, out float flankerYaw, out float foundYaw);
            ServerTurnFor(i, s, now, found, foundYaw, flanker, flankerYaw);
            ServerSetTarget(i, found);
        }

        s.turn = GarrisonRules.StepTurn(s.turn, s.turnGoal, GarrisonRules.FlankTurnDegreesPerSecond * Time.deltaTime);
        s.suppression = GarrisonRules.DecaySuppression(s.suppression, Time.deltaTime);

        if (s.target == null || now < s.nextShotAt)
        {
            return;
        }

        if (!ServerTargetUsable(post, s.target) || !Visible(post, s.target, out Vector3 aimPoint))
        {
            // Gone behind cover: look again at once.
            s.nextScanAt = now;
            s.nextShotAt = now + 0.3f;
            return;
        }

        ServerFire(i, post, s, aimPoint);
    }

    private bool ServerTargetUsable(GarrisonPost post, PlayerNetworkHealth health)
    {
        if (health == null || !health.IsSpawned || health.State != PlayerLifeState.Alive || !health.ServerCanTakeDamage)
        {
            return false;
        }

        PlayerNetworkSetup setup = health.GetComponent<PlayerNetworkSetup>();
        return setup != null && setup.AssignedTeam != Team.Neutral && setup.AssignedTeam != post.team;
    }

    // Turning: a flanker he can see outside his arc has to stay in sight
    // for a while before he turns to him (not at once: flanking is a
    // reward); once turned he follows his man, and with nothing in sight for
    // a while he goes back to his window. Clients turn him at the same rate.
    private void ServerTurnFor(int i, ServerPost s, float now, PlayerNetworkHealth found, float foundYaw,
        PlayerNetworkHealth flanker, float flankerYaw)
    {
        if (found != null)
        {
            s.lastThreatAt = now;

            if (s.turnGoal != 0f)
            {
                ServerSetTurnGoal(i, s, foundYaw);
            }
        }
        else if (flanker != null)
        {
            s.lastThreatAt = now;

            if (s.flanker != flanker)
            {
                s.flanker = flanker;
                s.flankerSince = now;
            }
            else if (GarrisonRules.FlankerNoticed(s.flankerSince, now))
            {
                ServerSetTurnGoal(i, s, flankerYaw);
            }
        }
        else if (now - s.lastThreatAt >= GarrisonRules.TurnBackSeconds)
        {
            s.flanker = null;
            ServerSetTurnGoal(i, s, 0f);
        }
    }

    private void ServerSetTurnGoal(int i, ServerPost s, float goal)
    {
        s.turnGoal = GarrisonRules.NormalizeAngle(goal);

        // Small changes while he follows a man are not worth sending.
        if (Mathf.Abs(Mathf.DeltaAngle(s.sentTurnGoal, s.turnGoal)) >= 3f || (s.turnGoal == 0f && s.sentTurnGoal != 0f))
        {
            s.sentTurnGoal = s.turnGoal;
            ObserversTurn((byte)i, (short)Mathf.RoundToInt(s.turnGoal));
        }
    }

    // The nearest enemy in range, inside the arc round the way he faces now,
    // that the soldier can see; the current target is kept unless another
    // is much nearer. With none, the nearest he can see outside it (through
    // another opening) is the flanker. Yaws are from the window's facing.
    private PlayerNetworkHealth ServerFindTarget(GarrisonPost post, ServerPost s, out PlayerNetworkHealth flanker,
        out float flankerYaw, out float foundYaw)
    {
        PlayerNetworkHealth current = s.target;
        flanker = null;
        flankerYaw = 0f;
        foundYaw = 0f;
        ranked.Clear();
        outside.Clear();
        Vector3 eye = post.Eye;
        Vector3 home = post.transform.forward;
        home.y = 0f;
        Vector3 forward = Quaternion.Euler(0f, s.turn, 0f) * home;
        float range = GarrisonRules.Range(post.role);

        for (int c = 0; c < candidates.Count; c++)
        {
            (PlayerNetworkHealth health, PlayerNetworkSetup setup) = candidates[c];

            if (health == null || setup == null || !health.IsSpawned || health.State != PlayerLifeState.Alive
                || !health.ServerCanTakeDamage || setup.AssignedTeam == Team.Neutral || setup.AssignedTeam == post.team)
            {
                continue;
            }

            Vector3 chest = health.transform.position + Vector3.up * GarrisonRules.ChestHeight;
            Vector3 delta = chest - eye;
            float distance = delta.magnitude;

            if (distance > range || distance < 0.5f)
            {
                continue;
            }

            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float yaw = Vector3.SignedAngle(forward, flat, Vector3.up);
            float pitchUp = Mathf.Atan2(delta.y, flat.magnitude) * Mathf.Rad2Deg;

            if (!GarrisonRules.InPitch(pitchUp))
            {
                continue;
            }

            if (!GarrisonRules.InArc(yaw, post.arcLeft, post.arcRight))
            {
                outside.Add((c, distance));
                continue;
            }

            ranked.Add((c, GarrisonRules.TargetScore(distance, health == current)));
        }

        ranked.Sort((a, b) => a.score.CompareTo(b.score));

        // Line of sight is the costly part: only the few nearest are looked
        // for (a crowd behind cover would otherwise cost every post dozens
        // of raycasts a scan).
        int looked = 0;

        foreach (var entry in ranked)
        {
            if (++looked > MaxSightChecksPerScan)
            {
                break;
            }

            PlayerNetworkHealth health = candidates[entry.index].health;

            if (Visible(post, health, out _))
            {
                foundYaw = HomeYaw(post, home, health);
                return health;
            }
        }

        // The one he is already turning for is looked for first.
        outside.Sort((a, b) =>
        {
            bool aKnown = candidates[a.index].health == s.flanker;
            bool bKnown = candidates[b.index].health == s.flanker;
            return aKnown != bKnown ? (aKnown ? -1 : 1) : a.score.CompareTo(b.score);
        });

        looked = 0;

        foreach (var entry in outside)
        {
            if (++looked > MaxFlankChecksPerScan)
            {
                break;
            }

            PlayerNetworkHealth health = candidates[entry.index].health;

            if (Visible(post, health, out _))
            {
                flanker = health;
                flankerYaw = HomeYaw(post, home, health);
                break;
            }
        }

        return null;
    }

    private readonly List<(int index, float score)> outside = new List<(int, float)>();

    private static float HomeYaw(GarrisonPost post, Vector3 home, PlayerNetworkHealth health)
    {
        Vector3 flat = health.transform.position - post.transform.position;
        flat.y = 0f;
        return flat.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(home, flat, Vector3.up);
    }

    // A clear line from the soldier's eye (through his window) to the
    // chest, head or a crouched man's shoulders.
    private static bool Visible(GarrisonPost post, PlayerNetworkHealth health, out Vector3 point)
    {
        Vector3 eye = post.Eye;
        Vector3 feet = health.transform.position;

        foreach (float height in AimHeights)
        {
            point = feet + Vector3.up * height;

            if (ServerValidation.HasLineOfSight(eye, point))
            {
                return true;
            }
        }

        point = feet + Vector3.up * GarrisonRules.ChestHeight;
        return false;
    }

    // Smoke that has gone off (grenades and the Officer's shells), while its
    // cloud stands.
    private readonly List<(Vector3 centre, float at, SmokeSize size)> smokes = new List<(Vector3, float, SmokeSize)>();

    public void ServerSmoke(Vector3 centre, SmokeSize size)
    {
        smokes.Add((centre, Time.time, size));
    }

    public void ServerClearSmoke()
    {
        smokes.Clear();
    }

    private bool ThroughSmoke(Vector3 from, Vector3 to)
    {
        for (int i = smokes.Count - 1; i >= 0; i--)
        {
            float age = Time.time - smokes[i].at;

            if (age >= smokes[i].size.Seconds)
            {
                smokes.RemoveAt(i);
                continue;
            }

            Vector3 a = from - smokes[i].centre, b = to - smokes[i].centre;

            if (SmokeRules.Crosses(a.x, a.y, a.z, b.x, b.y, b.z, SmokeRules.RadiusAt(age, smokes[i].size)))
            {
                return true;
            }
        }

        return false;
    }

    private void ServerFire(int i, GarrisonPost post, ServerPost s, Vector3 aimPoint)
    {
        Vector3 eye = post.Eye;
        Vector3 feet = s.target.transform.position;

        // Now and then he goes for the head, if it shows.
        if (Random.value < GarrisonRules.HeadAimChance)
        {
            Vector3 head = feet + Vector3.up * GarrisonRules.HeadHeight;

            if (ServerValidation.HasLineOfSight(eye, head))
            {
                aimPoint = head;
            }
        }

        float distance = Vector3.Distance(eye, aimPoint);
        float spread = GarrisonRules.SuppressedSpread(
            GarrisonRules.AimSpreadMetres(post.role, distance, s.targetSpeed, s.shotsAtTarget, accuracyScale), s.suppression);
        Vector2 offset = Random.insideUnitCircle * spread;

        // Through smoke, or out of or into gas.
        if (ThroughSmoke(eye, aimPoint) || GasField.At(post.transform.position) > 0.25f || GasField.At(feet) > 0.25f)
        {
            float aside = GarrisonRules.SmokeAimOff(Random.value, Random.value);
            offset.x = aside != 0f ? aside : offset.x;
        }

        Vector3 toAim = (aimPoint - eye).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, toAim).normalized;
        Vector3 up = Vector3.Cross(toAim, right);
        Vector3 direction = (aimPoint + right * offset.x + up * offset.y - eye).normalized;
        float range = GarrisonRules.Range(post.role);

        int count = Physics.RaycastNonAlloc(eye, direction, shotHits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(shotHits, 0, count, HitDistanceComparer.Instance);

        PlayerNetworkHealth victim = null;
        float multiplier = 1f;
        bool headshot = false;
        bool hitWorld = false;
        Vector3 end = eye + direction * range;
        Vector3 normal = Vector3.zero;

        for (int h = 0; h < count; h++)
        {
            Collider hitCollider = shotHits[h].collider;

            if (hitCollider == null || hitCollider.GetComponentInParent<GarrisonBody>() != null)
            {
                continue;
            }

            PlayerNetworkHealth health = hitCollider.GetComponentInParent<PlayerNetworkHealth>();

            if (health != null)
            {
                // Rounds pass their own side (no friendly fire from the
                // garrison) and the downed (they are never shot at).
                if (!ServerTargetUsable(post, health))
                {
                    continue;
                }

                victim = health;
                end = shotHits[h].point;
                HitboxDamageZone zone = hitCollider.GetComponentInParent<HitboxDamageZone>();

                if (zone != null)
                {
                    multiplier = zone.damageMultiplier;
                    headshot = zone.countsAsHeadshot;
                }

                break;
            }

            if (hitCollider.GetComponentInParent<HealthComponent>() != null)
            {
                continue;
            }

            end = shotHits[h].point;
            normal = shotHits[h].normal;
            hitWorld = true;
            break;
        }

        GarrisonRole role = post.role;
        float shotDistance = Vector3.Distance(eye, end);
        PlayerSuppression.ServerApplyShotSuppression(d => GarrisonRules.Damage(role, d, false) * damageScale,
            eye, end, post.team, SuppressionId(i), victim != null ? victim.NetworkObject : null);

        if (victim != null)
        {
            float damage = GarrisonRules.Damage(role, shotDistance, headshot) * multiplier * damageScale;
            float travel = shotDistance / Mathf.Max(50f, GarrisonRules.MuzzleVelocity(role));
            StartCoroutine(ServerHitAfterTravel(victim, damage, eye, direction, headshot, travel,
                role == GarrisonRole.Lmg ? "Garrison LMG" : "Garrison rifle"));
        }

        ObserversFire((byte)i, end, hitWorld, normal);

        s.shotsAtTarget++;

        if (role == GarrisonRole.Lmg)
        {
            if (s.burstLeft <= 0)
            {
                s.burstLeft = GarrisonRules.BurstLength(Random.value);
            }

            s.burstLeft--;
        }

        float delay = GarrisonRules.NextShotDelay(role, s.burstLeft > 0, Random.value);
        s.nextShotAt = Time.time + (s.burstLeft > 0 ? delay : GarrisonRules.SuppliedDelay(
            GarrisonRules.SuppressedDelay(delay, s.suppression), Time.time < s.suppliedUntil));
    }

    // Each post is its own "shooter" for suppression's per-attacker
    // throttle, never a real client id.
    private static int SuppressionId(int post) => -1000 - post;

    private IEnumerator ServerHitAfterTravel(PlayerNetworkHealth victim, float damage, Vector3 origin, Vector3 direction,
        bool headshot, float travel, string label)
    {
        if (travel > 0f)
        {
            yield return new WaitForSeconds(travel);
        }

        if (victim == null || !victim.IsSpawned || victim.State != PlayerLifeState.Alive)
        {
            yield break;
        }

        bool killed = victim.ServerTakeGarrisonDamage(damage, origin, label);

        if (killed && headshot)
        {
            PlayerSuppression.ServerApplyHeadshotKillEffect(victim.NetworkObject);
        }

        if (PlayerNetworkSetup.HelmetComesOff(headshot, true, killed, victim.State))
        {
            PlayerNetworkSetup victimSetup = victim.GetComponent<PlayerNetworkSetup>();

            if (victimSetup != null)
            {
                victimSetup.ServerNotifyHelmetPop(direction);
            }
        }
    }

    // A soldier killed by a headshot loses his helmet (clients; it goes back
    // on when the post is manned again).
    public void ServerPopHelmet(int post, Vector3 shooterPosition)
    {
        if (!IsServerInitialized || post < 0 || post >= posts.Length)
        {
            return;
        }

        ObserversPopHelmet((byte)post, posts[post].transform.position - shooterPosition);
    }

    [ObserversRpc]
    private void ObserversFlinch(byte post)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].PlayHit();
        }
    }

    [ObserversRpc]
    private void ObserversPopHelmet(byte post, Vector3 direction)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].PopHelmet(direction);
        }
    }

    private sealed class HitDistanceComparer : IComparer<RaycastHit>
    {
        public static readonly HitDistanceComparer Instance = new HitDistanceComparer();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }

    // ---- Damage from players (weapons call these on the server) ----

    // The impact has to be on the soldier: near his body axis, feet to just
    // over his head.
    // tolerance: his body, and the half metre he may stand off his post
    // (GarrisonRules.Stand).
    public bool ServerIsHitNearPost(int post, Vector3 point, float tolerance = 1.15f)
    {
        if (!IsServerInitialized || post < 0 || post >= posts.Length || (PostState)syncStates[post] != PostState.Manned)
        {
            return false;
        }

        Vector3 feet = posts[post].transform.position;
        float distance = PositionHistory.DistanceToBodyAxis(feet.x, feet.y, feet.z, point.x, point.y, point.z,
            0f, posts[post].eyeHeight + 0.35f);
        return distance <= tolerance;
    }

    public Team TeamOf(int post)
    {
        return post >= 0 && posts != null && post < posts.Length ? posts[post].team : Team.Neutral;
    }

    // Applies damage from a player of attackerTeam. Returns whether it
    // landed (a garrison takes no damage from its own side); killed says
    // whether it was the last of him.
    public bool ServerDamagePost(int post, float damage, Team attackerTeam, out bool killed)
    {
        killed = false;

        if (!IsServerInitialized || post < 0 || post >= posts.Length || damage <= 0f
            || (PostState)syncStates[post] != PostState.Manned || attackerTeam == posts[post].team)
        {
            return false;
        }

        ServerPost s = server[post];
        s.health -= damage;

        if (s.health > 0f)
        {
            // He flinches; an automatic weapon does not send one per round.
            if (Time.time >= s.nextFlinchAt)
            {
                s.nextFlinchAt = Time.time + 0.3f;
                ObserversFlinch((byte)post);
            }

            return true;
        }

        killed = true;
        ServerSetTarget(post, null);
        ServerSetState(post, PostState.Dead);
        Debug.Log("[Garrison] Post " + post + " (" + posts[post].team + " " + posts[post].role + ") killed.");
        return true;
    }

    // A supply box's tick (FortificationManager.ApplyCrateEffects): the men
    // in its reach, by the players' own rule. Ammo: they fire faster until
    // the next tick is well overdue. Medical: healed as a player is.
    public void ServerSupply(bool ammo, Team team, Vector3 box, float radius, float interval, float heal)
    {
        if (!IsServerInitialized || posts == null || server == null)
        {
            return;
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned || posts[i].team != team
                || Vector3.Distance(posts[i].transform.position, box) > radius)
            {
                continue;
            }

            if (ammo)
            {
                server[i].suppliedUntil = Time.time + interval * 1.5f;
            }
            else
            {
                // Half while he burns, as players.
                server[i].health = GarrisonRules.Heal(server[i].health, Time.time < server[i].burnUntil ? heal * 0.5f : heal);
            }
        }
    }

    // Return fire: a round (any shooter's, from PlayerSuppression's shot
    // scan) that passes close to an enemy soldier's head suppresses him.
    // weightAt gives what the round could do at a distance.
    public void ServerShotPassed(System.Func<float, float> weightAt, Vector3 start, Vector3 end, Team shooterTeam)
    {
        if (!IsServerInitialized || posts == null || server == null || weightAt == null)
        {
            return;
        }

        Vector3 line = end - start;
        float lengthSquared = line.sqrMagnitude;

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned || !GarrisonRules.Suppresses(shooterTeam, posts[i].team))
            {
                continue;
            }

            Vector3 head = posts[i].Eye;
            float t = lengthSquared > 0.0001f ? Mathf.Clamp01(Vector3.Dot(head - start, line) / lengthSquared) : 0f;

            if (Vector3.Distance(head, start + line * t) > GarrisonRules.NearMissMetres)
            {
                continue;
            }

            server[i].suppression = GarrisonRules.AddSuppression(server[i].suppression, weightAt(Vector3.Distance(start, head)));
        }
    }

    // An incendiary's fire (PlayerNetworkSetup.ServerFireCreep, twice a
    // second): whoever it touches burns on after it, by the players' rule.
    public void ServerIgniteNear(Vector3 fire, float radius, float maxHeight, float damagePerSecond, float seconds,
        Team throwerTeam, System.Action<float, bool> report)
    {
        if (!IsServerInitialized || posts == null || server == null)
        {
            return;
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned || posts[i].team == throwerTeam)
            {
                continue;
            }

            Vector3 flat = posts[i].transform.position - fire;
            float height = Mathf.Abs(flat.y);
            flat.y = 0f;

            if (flat.magnitude > radius || height > maxHeight)
            {
                continue;
            }

            ServerPost s = server[i];

            if (Time.time >= s.burnUntil)
            {
                s.nextBurnAt = Time.time + BurnTick;
                s.burnDps = 0f;
            }

            s.burnUntil = Time.time + seconds;
            s.burnDps = Mathf.Max(s.burnDps, damagePerSecond);
            s.burnTeam = throwerTeam;
            s.burnReport = report;

            if (Time.time >= s.nextBurnShowAt)
            {
                s.nextBurnShowAt = Time.time + 1f;
                ObserversBurning((byte)i, seconds);
            }
        }
    }

    private const float BurnTick = 0.5f;

    private void ServerBurn(int i, float now)
    {
        ServerPost s = server[i];
        s.nextBurnAt = now + BurnTick;
        float damage = s.burnDps * BurnTick;
        System.Action<float, bool> report = s.burnReport;

        if (ServerDamagePost(i, damage, s.burnTeam, out bool killed))
        {
            report?.Invoke(damage, killed);
        }
    }

    // Grenades: the same falloff and cover rule as on players. report gets
    // (damage, killed) per soldier hit, for the thrower's hit marker.
    // damageAt: what it does to a man standing there.
    public void ServerBlast(Vector3 position, float radius, Team throwerTeam,
        System.Func<Vector3, float> damageAt, System.Action<float, bool> report)
    {
        if (!IsServerInitialized || posts == null)
        {
            return;
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned || posts[i].team == throwerTeam)
            {
                continue;
            }

            Vector3 feet = posts[i].transform.position;
            float distance = Vector3.Distance(feet, position);

            // Rattled well past the lethal radius, as players are.
            float reach = radius * 1.6f;

            if (distance < reach && server != null)
            {
                server[i].suppression = GarrisonRules.AddBlastSuppression(server[i].suppression, 1f - distance / reach);
            }

            float damage = damageAt(feet);

            if (damage > 0f && ServerDamagePost(i, damage, throwerTeam, out bool killed))
            {
                report?.Invoke(damage, killed);
            }
        }
    }

    // ---- Manning a post again ----

    private bool ServerCanMan(int post, NetworkConnection sender, out PlayerNetworkSetup setup, out int cost)
    {
        setup = null;
        cost = 0;

        if (post < 0 || post >= posts.Length || sender == null || sender.FirstObject == null || !server[post].active)
        {
            return false;
        }

        TeamTicketManager tickets = TeamTicketManager.Instance;

        if (tickets != null && !GarrisonRules.PhaseFires(tickets.CurrentPhase))
        {
            return false;
        }

        setup = sender.FirstObject.GetComponent<PlayerNetworkSetup>();
        PlayerNetworkHealth health = sender.FirstObject.GetComponent<PlayerNetworkHealth>();

        if (setup == null || health == null)
        {
            return false;
        }

        GarrisonPost p = posts[post];
        cost = GarrisonRules.ManCost(p.role, rifleManCost, lmgManCost);
        int supplies = FortificationManager.Instance != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        Vector3 feet = setup.transform.position;
        float distance = Vector3.Distance(new Vector3(feet.x, 0f, feet.z), new Vector3(p.transform.position.x, 0f, p.transform.position.z));

        // A little slack over the client's own check for movement in flight.
        return GarrisonRules.CanMan(true, (PostState)syncStates[post] == PostState.Manned,
            health.State == PlayerLifeState.Alive, setup.AssignedTeam, p.team, distance - 0.6f,
            cost == 0 ? int.MaxValue : supplies, cost);
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerBeginMan(byte post, NetworkConnection sender = null)
    {
        if (sender != null && ServerCanMan(post, sender, out _, out _))
        {
            manStarts[sender.ClientId] = (post, Time.time);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerFinishMan(byte post, NetworkConnection sender = null)
    {
        if (sender == null || !manStarts.TryGetValue(sender.ClientId, out (int post, float time) start) || start.post != post)
        {
            return;
        }

        manStarts.Remove(sender.ClientId);

        // The hold is timed here, not trusted from the client.
        if (Time.time - start.time < GarrisonRules.ManHoldSeconds - 0.4f
            || !ServerCanMan(post, sender, out PlayerNetworkSetup setup, out int cost))
        {
            return;
        }

        if (cost > 0 && (FortificationManager.Instance == null || !FortificationManager.Instance.ServerTrySpendSupplies(setup.AssignedTeam, cost)))
        {
            return;
        }

        ServerSetState(post, PostState.Manned);
        Debug.Log("[Garrison] " + setup.PlayerName + " manned post " + post + " (" + posts[post].role + ", " + cost + " supplies).");
    }

    // ===================================================================
    // Clients
    // ===================================================================

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (FrontAmbience.Headless || views != null)
        {
            return;
        }

        viewRoot = new GameObject("Garrison Soldiers (runtime)").transform;
        views = new GarrisonSoldierView[posts.Length];

        for (int i = 0; i < posts.Length; i++)
        {
            views[i] = GarrisonSoldierView.Create(this, posts[i], i, viewRoot);
            views[i].SetState(StateOf(i), true);
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();

        if (viewRoot != null)
        {
            Destroy(viewRoot.gameObject);
        }

        viewRoot = null;
        views = null;
    }

    [ObserversRpc]
    private void ObserversAim(byte post, NetworkObject target)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].SetTarget(target != null ? target.transform : null);
        }
    }

    [ObserversRpc]
    private void ObserversTurn(byte post, short goalDegrees)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].SetTurnGoal(goalDegrees);
        }
    }

    [ObserversRpc]
    private void ObserversBurning(byte post, float seconds)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Burn(seconds);
        }
    }

    [ObserversRpc]
    private void ObserversSpotted(byte post, Team spottingTeam)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Spot(spottingTeam, spotDuration);
        }
    }

    [ObserversRpc]
    private void ObserversFire(byte post, Vector3 end, bool hitWorld, Vector3 normal)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].PlayFire(end, hitWorld, normal);
        }
    }

    public void EjectBrass(GarrisonRole role, Vector3 breech, Quaternion frame)
    {
        SpentBrass.Eject(role == GarrisonRole.Lmg ? WeaponId.Lmg : WeaponId.BoltAction, breech, frame, fireSoundVolume);
    }

    // Sound, flash and the strike, from GarrisonSoldierView.
    public void PlayShotEffects(GarrisonRole role, Vector3 muzzle, Vector3 end, bool hitWorld, Vector3 normal)
    {
        // Heard as the gun he is seen with (his rifle does the semi-auto's
        // damage but is a bolt-action to look at).
        WeaponSounds.PlayShotAt(role == GarrisonRole.Lmg ? WeaponId.Lmg : WeaponId.BoltAction, fireSound, muzzle,
            fireSoundVolume * (role == GarrisonRole.Lmg ? 0.85f : 1f) * GameSettings.Volume(SoundCategory.Weapons));

        if (muzzleFlashPrefab != null)
        {
            Vector3 direction = end - muzzle;
            GameObject flash = Instantiate(muzzleFlashPrefab, muzzle,
                direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : Quaternion.identity);
            PlayOnce(flash);
            Destroy(flash, 0.25f);
        }

        if (hitWorld)
        {
            float travel = Vector3.Distance(muzzle, end) / Mathf.Max(50f, GarrisonRules.MuzzleVelocity(role));
            StartCoroutine(ImpactAfter(end, normal, travel));
        }
    }

    private IEnumerator ImpactAfter(Vector3 point, Vector3 normal, float delay)
    {
        yield return new WaitForSeconds(delay);

        ImpactEffects.Play(point, normal, null, ImpactSurface.Dirt, bulletImpactPrefab, 2f);
    }

    private static void PlayOnce(GameObject effect)
    {
        foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            particles.Clear();
            particles.Play();
        }
    }

    // ---- The local player: manning prompt ----

    private int promptPost = -1;
    private int holdingPost = -1;
    private float holdStarted;
    private bool waitForRelease;
    private string promptText;
    private float promptProgress;

    private void ClientTick()
    {
        if (views != null)
        {
            for (int i = 0; i < views.Length && i < syncStates.Count; i++)
            {
                if (views[i] != null)
                {
                    views[i].SetState((PostState)syncStates[i], false);
                }
            }

            RefreshContrast();
        }

        UpdatePrompt();
    }

    // Enemy soldiers get the same colour boost as enemy players
    // (PlayerNetworkSetup.boostEnemyContrast), re-checked as the viewer's
    // team becomes known or changes.
    private float nextContrastCheck;

    private void RefreshContrast()
    {
        if (Time.unscaledTime < nextContrastCheck)
        {
            return;
        }

        nextContrastCheck = Time.unscaledTime + 1f;
        Team? viewer = PlayerNetworkSetup.LocalViewerTeam();

        foreach (GarrisonSoldierView view in views)
        {
            if (view != null)
            {
                view.SetContrast(Contrast != null && viewer.HasValue && viewer.Value != Team.Neutral
                    && view.Post.team != viewer.Value, Contrast);
            }
        }
    }

    private void UpdatePrompt()
    {
        promptPost = -1;
        promptText = null;
        promptProgress = 0f;

        NetworkObject mine = ClientManager != null && ClientManager.Connection != null ? ClientManager.Connection.FirstObject : null;
        PlayerNetworkSetup setup = mine != null ? mine.GetComponent<PlayerNetworkSetup>() : null;
        PlayerNetworkHealth health = mine != null ? mine.GetComponent<PlayerNetworkHealth>() : null;
        bool held = GameSettings.Held(GameAction.Revive);

        if (!held)
        {
            waitForRelease = false;
        }

        if (setup == null || health == null || health.State != PlayerLifeState.Alive || posts == null)
        {
            holdingPost = -1;
            return;
        }

        // The nearest killed post of your own side within reach.
        Vector3 feet = setup.transform.position;
        float best = GarrisonRules.ManReach;

        for (int i = 0; i < posts.Length && i < syncStates.Count; i++)
        {
            if ((PostState)syncStates[i] != PostState.Dead || posts[i].team != setup.AssignedTeam)
            {
                continue;
            }

            Vector3 at = posts[i].transform.position;
            float distance = Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(at.x, at.z));

            if (distance <= best && Mathf.Abs(feet.y - at.y) < 2f)
            {
                best = distance;
                promptPost = i;
            }
        }

        if (promptPost < 0)
        {
            holdingPost = -1;
            return;
        }

        GarrisonPost post = posts[promptPost];
        int cost = GarrisonRules.ManCost(post.role, rifleManCost, lmgManCost);
        int supplies = FortificationManager.Instance != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        string what = post.role == GarrisonRole.Lmg ? "THE GUN" : "THE POST";
        string key = GameSettings.DisplayName(GameAction.Revive).ToUpperInvariant();

        if (cost > 0 && supplies < cost)
        {
            promptText = "MAN " + what + ": " + cost + " SUPPLIES (TEAM HAS " + supplies + ")";
            holdingPost = -1;
            return;
        }

        promptText = "HOLD " + key + " TO MAN " + what + (cost > 0 ? "  ·  " + cost + " SUPPLIES" : "");

        if (!held || waitForRelease)
        {
            holdingPost = -1;
            return;
        }

        if (holdingPost != promptPost)
        {
            holdingPost = promptPost;
            holdStarted = Time.time;
            ServerBeginMan((byte)promptPost);
        }

        promptProgress = Mathf.Clamp01((Time.time - holdStarted) / GarrisonRules.ManHoldSeconds);

        if (promptProgress >= 1f)
        {
            ServerFinishMan((byte)promptPost);
            holdingPost = -1;
            waitForRelease = true;
        }
    }

    private GUIStyle promptStyle;

    private void OnGUI()
    {
        // Spotted soldiers: the players' marker, for the team that spotted
        // them (drawn in screen pixels, before the HUD scale).
        if (views != null && Event.current.type == EventType.Repaint)
        {
            foreach (GarrisonSoldierView view in views)
            {
                if (view != null && view.IsSpottedFor(ClassSelectHud.LastKnownTeam))
                {
                    PlayerNetworkSetup.DrawSpotMarker(view.Post.transform.position);
                }
            }
        }

        if (string.IsNullOrEmpty(promptText))
        {
            return;
        }

        GuiScale.Begin();

        if (promptStyle == null)
        {
            promptStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.93f, 0.9f, 0.8f) }
            });
        }

        float width = 520f;
        Rect box = new Rect((GuiScale.Width - width) * 0.5f, GuiScale.Height * 0.62f, width, 40f);
        GuiScale.RoundedBox(box, new Color(0f, 0f, 0f, 0.55f), 6f);

        if (promptProgress > 0f)
        {
            GuiScale.RoundedBox(new Rect(box.x, box.yMax - 4f, box.width * promptProgress, 4f), new Color(0.85f, 0.78f, 0.55f, 0.95f), 2f);
        }

        GUI.Label(box, promptText, promptStyle);
    }
}
