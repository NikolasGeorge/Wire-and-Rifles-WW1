using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Garrison posts: stationary soldiers at the bunker windows who defend
// their own side. They never move, so there is no pathfinding: each one
// turns within his window, notices the enemies he can see, takes one,
// then fires with "ok" accuracy (GarrisonRules; what he sees, hears and
// remembers is in GarrisonManager.Senses.cs). Killed soldiers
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
public partial class GarrisonManager : NetworkBehaviour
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

    [Header("Elites (team supplies, a toolbox in reach)")]
    public int rifleEliteCost = 60;
    public int lmgEliteCost = 120;

    [Header("Look (set by the map builder)")]
    [Tooltip("Player prefab: the soldier animator, avatar, rifle sound and effects come from it.")]
    public GameObject playerPrefab;

    private readonly SyncList<byte> syncStates = new SyncList<byte>();
    private readonly SyncList<byte> syncElites = new SyncList<byte>(); // EliteKind; stays on a dead one till the post is manned again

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

    public EliteKind EliteAt(int post)
    {
        return post >= 0 && post < syncElites.Count ? (EliteKind)syncElites[post] : EliteKind.None;
    }

    public GarrisonPost PostAt(int post)
    {
        return posts != null && post >= 0 && post < posts.Length ? posts[post] : null;
    }

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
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
                    reloadSoundVolume = rifle.weaponData.reloadSoundVolume;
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
        public float targetSpeed;
        public float nextScanAt, lastScanAt;
        public float nextShotAt;
        public int shotsAtTarget;
        public int burstLeft;
        public int burstRound;   // which one of it he fired last, 0 = the first

        // Seen but not noticed yet (ServerNotice): how far he is with it, 0 to 1, how long all of it takes, when he has him.
        public PlayerNetworkHealth glimpse;
        public float noticed, noticeTakes = 1f, noticeAt;
        public bool expects;     // where his gun lies already
        public Vector3 seenAt;   // his man, as he last saw him

        // His man is gone behind something: his gun stays there. blind: the gunner has a burst for it.
        public Vector3 holdAt;
        public float holdUntil;
        public bool blind;

        // What is in his gun (ServerLoads).
        public int rounds, magazine;
        public float reloadTakes, reloadAt, reloadUntil;

        // Heard something behind him, looked at something, a grenade by him.
        public float glanceFrom, glanceYaw, glanceUntil, nextGlanceAt, duckUntil;

        // Turning to a flanker (GarrisonRules.FlankNoticeSeconds): degrees
        // from his window's facing, now and where he is turning to.
        public float turn;
        public float turnGoal;
        public float turnSpeed;
        public float turnFrom;   // his head goes first
        public float sentTurnGoal;
        public PlayerNetworkHealth flanker;
        public float flankerSince;
        public float lastThreatAt;

        // Return fire (GarrisonRules.AddSuppression): 0..1.
        public float suppression;
        public float nextFlinchAt;

        // Back from his window (GarrisonRules.IsPinned), and up at it for the next shot. The clients are told.
        public bool pinned;
        public bool up;
        public float nextDuckAt;

        // A friendly ammo box was in reach until then.
        public float suppliedUntil;

        // Alight from an incendiary (ServerIgniteNear).
        public float burnUntil;
        public float burnDps;
        public float flamesSince, flamesAt = -99f;
        public float nextBurnAt;
        public float nextBurnShowAt;
        public Team burnTeam;
        public System.Action<float, bool> burnReport;
    }

    private ServerPost[] server;
    private bool pendingManning;
    private float nextActiveCheck;
    private static readonly RaycastHit[] shotHits = new RaycastHit[24];
    private readonly Dictionary<int, (int post, bool elite, float time)> manStarts = new Dictionary<int, (int, bool, float)>();

    public override void OnStartServer()
    {
        base.OnStartServer();

        server = new ServerPost[posts.Length];
        syncStates.Clear();
        syncElites.Clear();

        for (int i = 0; i < posts.Length; i++)
        {
            server[i] = new ServerPost();
            syncStates.Add((byte)PostState.Empty);
            syncElites.Add((byte)EliteKind.None);
        }

        ServerFindBunkers();
        candidates.Clear();
        byBody.Clear();
        pendingManning = true;
        Debug.Log("[Garrison] " + posts.Length + " posts in " + bunkers.Count + " bunkers.");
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
            BuildViews();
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
        using FrameCosts.Taken cost = FrameCosts.Of("garrison");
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

        ServerWatchPlayers(now, fighting);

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
                ServerSetPinned(i, false);
                server[i].glimpse = null;
                server[i].holdUntil = 0f;
                server[i].glanceFrom = 0f;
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
        s.glimpse = null;
        s.holdUntil = 0f;
        s.blind = false;
        s.glanceFrom = 0f;
        s.glanceUntil = 0f;
        s.duckUntil = 0f;
        s.shotsAtTarget = 0;
        s.burstLeft = 0;
        s.nextShotAt = 0f;
        s.nextScanAt = Time.time + Random.Range(0f, ScanInterval);
        s.turn = 0f;
        s.turnGoal = 0f;
        s.turnSpeed = 0f;
        s.turnFrom = 0f;
        s.flanker = null;
        s.suppression = 0f;
        ServerSetPinned(i, false);
        s.burnUntil = 0f;
        s.burnReport = null;

        // Back to his window on clients too (a round reset keeps the state
        // Manned, so the views would not reset themselves).
        if (s.sentTurnGoal != 0f)
        {
            s.sentTurnGoal = 0f;
            ObserversTurn((byte)i, 0);
        }

        if (state != PostState.Dead && syncElites[i] != (byte)EliteKind.None)
        {
            syncElites[i] = (byte)EliteKind.None;
        }

        ServerFill(i);

        if (syncStates[i] != (byte)state)
        {
            syncStates[i] = (byte)state;
        }
    }

    private void ServerSetPinned(int i, bool pinned)
    {
        if (server[i].pinned != pinned)
        {
            server[i].pinned = pinned;
            server[i].up = false;
            ObserversPinned((byte)i, pinned);
        }
    }

    // tell: false if the clients hear of it otherwise (ObserversWatch).
    private void ServerSetTarget(int i, PlayerNetworkHealth target, bool tell = true)
    {
        ServerPost s = server[i];

        if (s.target == target)
        {
            return;
        }

        s.target = target;
        s.shotsAtTarget = target != null && s.expects ? 1 : 0;
        s.burstLeft = 0;
        s.up = false;
        s.blind = false;
        s.holdUntil = 0f;

        if (target != null)
        {
            s.targetSpeed = SpeedOf(target);
            s.nextShotAt = Mathf.Max(s.nextShotAt, Time.time + GarrisonSenses.AimSeconds(posts[i].role, s.expects));
        }

        if (tell) ObserversAim((byte)i, target != null ? target.NetworkObject : null);
    }

    private void ServerThink(int i, float now)
    {
        ServerPost s = server[i];
        GarrisonPost post = posts[i];

        if (now >= s.nextScanAt)
        {
            float elapsed = Mathf.Clamp(now - s.lastScanAt, 0f, 1f);
            s.lastScanAt = now;
            s.nextScanAt = now + ScanInterval;

            if (s.target != null)
            {
                s.targetSpeed = SpeedOf(s.target);
            }

            Candidate found = ServerFindTarget(i, s, out Vector3 seenAt, out PlayerNetworkHealth flanker, out float flankerYaw, out float foundYaw);
            ServerNotice(i, s, now, elapsed, found, seenAt, foundYaw);
            ServerTurnFor(i, s, now, found?.health, foundYaw, flanker, flankerYaw);
        }

        if (s.glimpse != null && now >= s.noticeAt)
        {
            PlayerNetworkHealth noticed = s.glimpse;
            s.glimpse = null;

            if (noticed != null)
            {
                ServerSetTarget(i, noticed);
                s.seenAt = noticed.transform.position + Vector3.up * GarrisonRules.ChestHeight;
            }
        }

        // Something behind him: round, a look, and back (ServerTurnFor).
        if (s.glanceFrom > 0f && now >= s.glanceFrom)
        {
            s.glanceFrom = 0f;

            if (s.target == null && s.glimpse == null && s.turnGoal == 0f)
            {
                s.glanceUntil = now + Mathf.Abs(s.glanceYaw) / GarrisonRules.FlankTurnDegreesPerSecond + 0.5f + GarrisonSenses.GlanceSeconds;
                ServerSetTurnGoal(i, s, s.glanceYaw);
            }
        }

        if (now >= s.turnFrom && (s.turn != s.turnGoal || s.turnSpeed != 0f))
        {
            s.turn = GarrisonRules.Turn(s.turn, s.turnGoal, ref s.turnSpeed,
                s.turnGoal == 0f ? GarrisonRules.BackTurnDegreesPerSecond : GarrisonRules.FlankTurnDegreesPerSecond, Time.deltaTime);
        }

        s.suppression = GarrisonRules.DecaySuppression(s.suppression, Time.deltaTime);
        ServerSetPinned(i, now < s.duckUntil || GarrisonRules.IsPinned(s.pinned, s.suppression));

        if (ServerLoads(i, s, now) || now < s.duckUntil)
        {
            return;
        }

        if (s.pinned && !s.up && s.target != null && now >= s.nextShotAt - GarrisonRules.ComesUpSeconds)
        {
            s.up = true;
            ObserversComesUp((byte)i);
        }

        if (now < s.nextShotAt)
        {
            return;
        }

        if (s.target == null)
        {
            // The gunner, where his man went.
            if (s.blind && now < s.holdUntil && !s.pinned)
            {
                ServerFire(i, post, s, s.holdAt);
                s.blind = s.burstLeft > 0;
            }

            return;
        }

        // Not over his shoulder, half way round.
        if (Mathf.Abs(Mathf.DeltaAngle(s.turn, s.turnGoal)) > GarrisonRules.GunDownDegrees * 0.5f)
        {
            return;
        }

        if (!ServerTargetUsable(post, s.target) || !Visible(post, s.target, out Vector3 aimPoint))
        {
            // Gone behind cover: look again at once.
            ServerLose(i, s, now);
            s.nextScanAt = now;
            return;
        }

        s.seenAt = aimPoint;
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

    private void ServerFire(int i, GarrisonPost post, ServerPost s, Vector3 aimPoint)
    {
        Vector3 eye = post.Eye;
        float distance = Vector3.Distance(eye, aimPoint);
        float spread = GarrisonRules.SuppressedSpread(
            GarrisonRules.AimSpreadMetres(post.role, distance, s.targetSpeed, s.shotsAtTarget, accuracyScale, EliteAt(i)), s.suppression);
        s.burstRound = s.burstLeft > 0 ? s.burstRound + 1 : 0;
        spread *= GarrisonRules.LongBurstSpread(s.burstRound, post.role);
        Vector2 offset = Random.insideUnitCircle * spread;

        // Through smoke or gas, out of it or into it.
        if (SmokeField.Crosses(eye, aimPoint) || GasField.Crosses(eye, aimPoint))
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
        EliteKind elite = EliteAt(i);
        WeaponProfile with = GarrisonRules.Gun(role, elite, post.team);
        float pins = GarrisonRules.Pins(with);
        PlayerSuppression.ServerApplyShotSuppression(d => WeaponProfiles.DamageAt(with, d) * damageScale * pins,
            eye, end, post.team, SuppressionId(i), victim != null ? victim.NetworkObject : null,
            onBunkers: d => WeaponProfiles.DamageAt(with, d) * damageScale);

        if (victim != null)
        {
            // Wherever it strikes him: the garrison scores no headshots.
            float damage = WeaponProfiles.DamageAt(with, shotDistance) * damageScale;
            float travel = shotDistance / Mathf.Max(50f, with.muzzleVelocity);
            StartCoroutine(ServerHitAfterTravel(victim, damage, eye, direction, travel,
                role == GarrisonRole.Lmg ? "Garrison LMG" : "Garrison rifle"));
        }

        ObserversFire((byte)i, end, hitWorld, normal);

        s.shotsAtTarget++;
        s.rounds--;

        if (GarrisonRules.FiresBursts(role, elite))
        {
            if (s.burstLeft <= 0)
            {
                s.burstLeft = GarrisonRules.BurstLength(Random.value, Time.time < s.suppliedUntil, role);
            }

            s.burstLeft--;
        }

        if (s.rounds <= 0)
        {
            s.burstLeft = 0;
            s.reloadAt = Time.time + GarrisonRules.ReloadAfter(role, elite);
        }

        s.up = s.up && s.burstLeft > 0;

        float delay = GarrisonRules.NextShotDelay(role, s.burstLeft > 0, Random.value, elite);
        s.nextShotAt = Time.time + (s.burstLeft > 0 ? delay : GarrisonRules.SuppliedDelay(role,
            GarrisonRules.SuppressedDelay(delay, s.suppression), Time.time < s.suppliedUntil, elite));
    }

    // Each post is its own "shooter" for suppression's per-attacker
    // throttle, never a real client id, nor a flamethrower's (PlayerSuppression.FireOf, -1000
    // and below: they were taken for fire, against which no cover helps).
    private static int SuppressionId(int post) => -200 - post;

    private IEnumerator ServerHitAfterTravel(PlayerNetworkHealth victim, float damage, Vector3 origin, Vector3 direction,
        float travel, string label)
    {
        if (travel > 0f)
        {
            yield return new WaitForSeconds(travel);
        }

        if (victim == null || !victim.IsSpawned || victim.State != PlayerLifeState.Alive)
        {
            yield break;
        }

        victim.ServerNotePush(SoldierRagdoll.PushFor(RagdollCause.Bullet, direction, RagdollRules.ShotStrength(damage)), false);
        victim.ServerTakeGarrisonDamage(damage, origin, label);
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
    private void ObserversPinned(byte post, bool pinned)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].SetPinned(pinned);
        }
    }

    [ObserversRpc]
    private void ObserversComesUp(byte post)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].ComeUp();
        }
    }

    [ObserversRpc]
    private void ObserversKilled(byte post, Vector3 push, bool head, ushort body)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Push(push, head, body);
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
    public Vector3 PostPosition(int post) => posts != null && post >= 0 && post < posts.Length ? posts[post].transform.position : Vector3.zero;

    // Of the last hit, what counted (PlayerNetworkHealth.ServerLanded).
    public float ServerLanded { get; private set; }

    // by, from (who did it, or where it burst): never left out, as with players. push: how his body is thrown if this kills him (SoldierRagdoll.PushFor).
    public bool ServerDamagePost(int post, float damage, Team attackerTeam, out bool killed, DamageType by, Vector3 from, Vector3 push = default, bool head = false)
    {
        killed = false;

        if (!IsServerInitialized || post < 0 || post >= posts.Length || damage <= 0f
            || (PostState)syncStates[post] != PostState.Manned || attackerTeam == posts[post].team)
        {
            return false;
        }

        ServerPost s = server[post];

        Vector3 looks = Quaternion.Euler(0f, s.turn, 0f) * posts[post].transform.forward, to = from - posts[post].transform.position;
        damage *= DamageRules.OnMan(by, EliteAt(post), DamageRules.IsBehind(looks.x, looks.z, to.x, to.z));
        ServerLanded = damage;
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
        ObserversKilled((byte)post, push, head, BodySync.NextBody());
        ServerSetTarget(post, null);
        ServerSetState(post, PostState.Dead);
        ServerMateFell(post);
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
    // weightAt gives what the round could do at a distance. shooter: the player who is seen and heard shooting, -1 = none.
    public void ServerShotPassed(System.Func<float, float> weightAt, Vector3 start, Vector3 end, Team shooterTeam, int shooter = -1)
    {
        if (!IsServerInitialized || posts == null || server == null || weightAt == null)
        {
            return;
        }

        Vector3 line = end - start;
        float lengthSquared = line.sqrMagnitude;
        float now = Time.time;

        if (shooter >= 0)
        {
            foreach (Candidate c in candidates)
            {
                if (c.client == shooter) c.shotAt = now;
            }

            ServerHear(start, shooterTeam, GarrisonSenses.ShotBehindMetres, now);
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned || !GarrisonRules.Suppresses(shooterTeam, posts[i].team))
            {
                continue;
            }

            Vector3 head = posts[i].Eye;

            // Idle: his head goes to where it came from.
            if (shooter >= 0 && now >= server[i].nextGlanceAt && server[i].target == null && server[i].glimpse == null
                && (head - start).sqrMagnitude < GarrisonSenses.ShotMetres * GarrisonSenses.ShotMetres)
            {
                Vector3 home = posts[i].transform.forward;
                home.y = 0f;
                ServerGlance(i, server[i], now, HomeYaw(posts[i], home, start), 2.5f);
            }

            float t = lengthSquared > 0.0001f ? Mathf.Clamp01(Vector3.Dot(head - start, line) / lengthSquared) : 0f;

            if (Vector3.Distance(head, start + line * t) > GarrisonRules.NearMissMetres)
            {
                continue;
            }

            server[i].suppression = GarrisonRules.AddSuppression(server[i].suppression, weightAt(Vector3.Distance(start, head)));

            if (server[i].suppression >= GarrisonRules.PinnedAt && Time.time >= server[i].nextDuckAt)
            {
                server[i].nextDuckAt = Time.time + GarrisonRules.DuckInterval;
                ObserversFlinch((byte)i);
            }
        }
    }

    // An incendiary's fire (PlayerNetworkSetup.ServerFireCreep, twice a
    // second): whoever it touches burns on after it, by the players' rule.
    public void ServerIgniteNear(FireField fire, float maxHeight, float damagePerSecond, float seconds,
        Team throwerTeam, System.Action<float, bool> report)
    {
        ServerIgniteWhere(feet => fire.Burns(feet, maxHeight), damagePerSecond, seconds, throwerTeam, report);
    }

    // burns: whether the fire has him, by where his feet are.
    public void ServerIgniteWhere(System.Func<Vector3, bool> burns, float damagePerSecond, float seconds,
        Team throwerTeam, System.Action<float, bool> report)
    {
        if (!IsServerInitialized || posts == null || server == null)
        {
            return;
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] == PostState.Manned && posts[i].team != throwerTeam && burns(posts[i].transform.position))
            {
                ServerIgnitePost(i, damagePerSecond, seconds, throwerTeam, report);
            }
        }
    }

    public void ServerIgnitePost(int i, float damagePerSecond, float seconds, Team throwerTeam, System.Action<float, bool> report)
    {
        if (!IsServerInitialized || posts == null || server == null || i < 0 || i >= posts.Length
            || (PostState)syncStates[i] != PostState.Manned || posts[i].team == throwerTeam)
        {
            return;
        }

        ServerPost s = server[i];

        if (Time.time >= s.burnUntil)
        {
            s.nextBurnAt = Time.time + BurnTick;
            s.burnDps = 0f;
        }

        if (!BurnRules.InFlames(Time.time - s.flamesAt)) s.flamesSince = Time.time;
        s.flamesAt = Time.time;
        s.burnUntil = Time.time + seconds;
        s.burnDps = Mathf.Max(s.burnDps, damagePerSecond);
        s.burnTeam = throwerTeam;
        s.burnReport = report;

        if (Time.time >= s.nextBurnShowAt)
        {
            s.nextBurnShowAt = Time.time + 1f;
            ObserversBurning((byte)i, seconds, throwerTeam);
        }
    }

    private const float BurnTick = 0.5f;

    private void ServerBurn(int i, float now)
    {
        ServerPost s = server[i];
        s.nextBurnAt = now + BurnTick;
        float damage = BurnRules.DamagePerSecond(s.burnDps, now - s.flamesSince, now - s.flamesAt) * BurnTick;
        System.Action<float, bool> report = s.burnReport;

        if (ServerDamagePost(i, damage, s.burnTeam, out bool killed, DamageType.Fire, posts[i].transform.position))
        {
            report?.Invoke(ServerLanded, killed);
        }
    }

    // Grenades: the same falloff and cover rule as on players. report gets
    // (damage, killed) per soldier hit, for the thrower's hit marker.
    // damageAt: what it does to a man standing there.
    public void ServerBlast(Vector3 position, float radius, Team throwerTeam,
        System.Func<Vector3, BodyStance, float> damageAt, System.Func<Vector3, Vector3> pushAt, System.Action<float, bool> report)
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

            float damage = damageAt(feet, posts[i].crouch ? BodyStance.Crouched : BodyStance.Standing);

            if (damage > 0f && ServerDamagePost(i, damage, throwerTeam, out bool killed, DamageType.Explosive, position, pushAt(feet)))
            {
                report?.Invoke(ServerLanded, killed);
            }
        }
    }

    // ---- Manning a post again ----

    // elite: not a dead post, but a man to be made an elite of.
    private bool ServerCanMan(int post, bool elite, NetworkConnection sender, out PlayerNetworkSetup setup, out int cost)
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
        cost = elite ? GarrisonRules.ManCost(p.role, rifleEliteCost, lmgEliteCost) : GarrisonRules.ManCost(p.role, rifleManCost, lmgManCost);
        int supplies = FortificationManager.Instance != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        Vector3 feet = setup.transform.position;
        float distance = Vector3.Distance(new Vector3(feet.x, 0f, feet.z), new Vector3(p.transform.position.x, 0f, p.transform.position.z));

        if (elite)
        {
            return FortificationManager.Instance != null && GarrisonRules.CanUpgrade((PostState)syncStates[post] == PostState.Manned, EliteAt(post),
                FortificationManager.Instance.ServerToolboxAt(p.transform.position, p.team), health.State == PlayerLifeState.Alive,
                setup.AssignedTeam, p.team, distance - 0.6f, supplies, cost);
        }

        // A little slack over the client's own check for movement in flight.
        return GarrisonRules.CanMan(true, (PostState)syncStates[post] == PostState.Manned,
            health.State == PlayerLifeState.Alive, setup.AssignedTeam, p.team, distance - 0.6f,
            cost == 0 ? int.MaxValue : supplies, cost);
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerBeginMan(byte post, bool elite, NetworkConnection sender = null)
    {
        if (sender != null && ServerCanMan(post, elite, sender, out _, out _))
        {
            manStarts[sender.ClientId] = (post, elite, Time.time);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerFinishMan(byte post, bool elite, NetworkConnection sender = null)
    {
        if (sender == null || !manStarts.TryGetValue(sender.ClientId, out (int post, bool elite, float time) start)
            || start.post != post || start.elite != elite)
        {
            return;
        }

        manStarts.Remove(sender.ClientId);

        // The hold is timed here, not trusted from the client.
        if (Time.time - start.time < GarrisonRules.ManHoldSeconds - 0.4f
            || !ServerCanMan(post, elite, sender, out PlayerNetworkSetup setup, out int cost))
        {
            return;
        }

        if (cost > 0 && (FortificationManager.Instance == null || !FortificationManager.Instance.ServerTrySpendSupplies(setup.AssignedTeam, cost)))
        {
            return;
        }

        if (elite)
        {
            EliteKind kind = GarrisonRules.EliteOf(posts[post].role);
            syncElites[post] = (byte)kind;
            server[post].health = GarrisonRules.Health;
            ServerFill(post); // his new gun, full
            Debug.Log("[Garrison] " + setup.PlayerName + " made post " + post + " a " + EliteRules.Get(kind).Name + " (" + cost + " supplies).");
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
        SpotMarks.Gather += ShowSpotMarks;

        if (FrontAmbience.Headless || views != null)
        {
            return;
        }

        viewRoot = new GameObject("Garrison Soldiers (runtime)").transform;
        views = new GarrisonSoldierView[posts.Length];

        viewsBuilt = 0;
    }

    // A few a frame: all of them at once stopped the picture for a fifth of a second.
    // Whatever comes in for a man who is not there yet is in his state when he is.
    // Not a coroutine: a round reset on a host stops those.
    private const int ViewsAFrame = 2;
    private int viewsBuilt;

    private void BuildViews()
    {
        for (int n = 0; n < ViewsAFrame && views != null && viewsBuilt < views.Length; n++, viewsBuilt++)
        {
            views[viewsBuilt] = GarrisonSoldierView.Create(this, posts[viewsBuilt], viewsBuilt, viewRoot);
            views[viewsBuilt].SetState(StateOf(viewsBuilt), true);
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        SpotMarks.Gather -= ShowSpotMarks;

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
    private void ObserversBurning(byte post, float seconds, Team whose)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Burn(seconds, whose);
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

    public void EjectBrass(WeaponId gun, Vector3 breech, Quaternion frame)
    {
        SpentBrass.Eject(gun, breech, frame, fireSoundVolume);
    }

    // Sound, flash and the strike, from GarrisonSoldierView.
    // gun: what he holds, for the flash to hang on.
    public void PlayShotEffects(GarrisonRole role, EliteKind elite, WeaponId seen, Team side, Transform gun, Vector3 muzzle, Vector3 end, bool hitWorld, Vector3 normal)
    {
        // Heard as the gun he is seen with (his rifle does the semi-auto's
        // damage but is a bolt-action to look at).
        WeaponSounds.PlayShotAt(seen, fireSound, muzzle,
            fireSoundVolume * (role == GarrisonRole.Lmg ? 0.85f : 1f) * GameSettings.Volume(SoundCategory.Weapons));

        MuzzleFlash.Show(muzzleFlashPrefab, gun, muzzle, end - muzzle);

        float travel = Vector3.Distance(muzzle, end) / Mathf.Max(50f, GarrisonRules.Gun(role, elite, side).muzzleVelocity);
        Tracer.Show(muzzle, end, travel);
        BulletCrack.Pass(muzzle, end, travel, side);
        StartCoroutine(ImpactAfter(muzzle, end, hitWorld, normal, travel));
    }

    private IEnumerator ImpactAfter(Vector3 from, Vector3 point, bool hitWorld, Vector3 normal, float delay)
    {
        yield return new WaitForSeconds(delay);

        SoldierRagdoll.Shot(from, point);

        if (!hitWorld)
        {
            yield break;
        }

        ImpactEffects.Play(point, normal, null, ImpactSurface.Dirt, bulletImpactPrefab, 2f);
    }

    // ---- The local player: manning prompt ----

    private int promptPost = -1;
    private int holdingPost = -1;
    private bool promptElite, holdingElite;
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
                    ShowElite(i);
                    views[i].SetState((PostState)syncStates[i], false);
                }
            }

            RefreshContrast();
        }

        UpdatePrompt();
    }

    private void ShowElite(int i)
    {
        EliteKind elite = EliteAt(i);

        if (views[i].Elite == elite || StateOf(i) == PostState.Dead && elite == EliteKind.None)
        {
            return;
        }

        // The man after an elite: a new one, for the plates do not come off.
        if (views[i].Elite != EliteKind.None)
        {
            views[i].SetState(PostState.Empty, true); // his gun, helmet and body back together first
            Destroy(views[i].gameObject);
            views[i] = GarrisonSoldierView.Create(this, posts[i], i, viewRoot);
            views[i].SetState(StateOf(i), true);
        }

        if (elite != EliteKind.None)
        {
            views[i].BecomeElite(elite);
        }

        nextContrastCheck = 0f;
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

        // The nearest killed post of your own side within reach; with none, the nearest man there who can be made an elite.
        promptPost = NearestPost(setup, PostState.Dead);
        promptElite = promptPost < 0;

        if (promptElite)
        {
            promptPost = NearestPost(setup, PostState.Manned);

            if (promptPost >= 0 && (FortificationManager.Instance == null
                || !FortificationManager.Instance.ToolboxSeenAt(posts[promptPost].transform.position, posts[promptPost].team)))
            {
                promptPost = -1;
            }
        }

        if (promptPost < 0)
        {
            holdingPost = -1;
            return;
        }

        GarrisonPost post = posts[promptPost];
        int cost = promptElite ? GarrisonRules.ManCost(post.role, rifleEliteCost, lmgEliteCost) : GarrisonRules.ManCost(post.role, rifleManCost, lmgManCost);
        int supplies = FortificationManager.Instance != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        string what = promptElite ? "MAKE HIM A " + EliteRules.Get(GarrisonRules.EliteOf(post.role)).Name.ToUpperInvariant()
            : post.role == GarrisonRole.Lmg ? "MAN THE GUN" : "MAN THE POST";
        string key = GameSettings.DisplayName(GameAction.Revive).ToUpperInvariant();

        if (cost > 0 && supplies < cost)
        {
            promptText = what + ": " + cost + " SUPPLIES (TEAM HAS " + supplies + ")";
            holdingPost = -1;
            return;
        }

        promptText = "HOLD " + key + " TO " + what + (cost > 0 ? "  ·  " + cost + " SUPPLIES" : "");

        // Nor with a man to revive before him, or his hands at his mask.
        if (!held || waitForRelease || ReviveInteractor.HasTarget || GasMask.HandsBusy)
        {
            holdingPost = -1;
            return;
        }

        if (holdingPost != promptPost || holdingElite != promptElite)
        {
            holdingPost = promptPost;
            holdingElite = promptElite;
            holdStarted = Time.time;
            ServerBeginMan((byte)promptPost, promptElite);
        }

        promptProgress = Mathf.Clamp01((Time.time - holdStarted) / GarrisonRules.ManHoldSeconds);

        if (promptProgress >= 1f)
        {
            ServerFinishMan((byte)promptPost, promptElite);
            holdingPost = -1;
            waitForRelease = true;
        }
    }

    private int NearestPost(PlayerNetworkSetup setup, PostState state)
    {
        Vector3 feet = setup.transform.position;
        float best = GarrisonRules.ManReach;
        int nearest = -1;

        for (int i = 0; i < posts.Length && i < syncStates.Count; i++)
        {
            if ((PostState)syncStates[i] != state || posts[i].team != setup.AssignedTeam || (state == PostState.Manned && EliteAt(i) != EliteKind.None))
            {
                continue;
            }

            Vector3 at = posts[i].transform.position;
            float distance = Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(at.x, at.z));

            if (distance <= best && Mathf.Abs(feet.y - at.y) < 2f)
            {
                best = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    private GUIStyle promptStyle;

    // Spotted soldiers: the players' mark, for the team that spotted them.
    private void ShowSpotMarks()
    {
        if (views == null)
        {
            return;
        }

        foreach (GarrisonSoldierView view in views)
        {
            if (view != null && view.IsSpottedFor(ClassSelectHud.LastKnownTeam))
            {
                SpotMarks.Show(view.Post.transform.position, view.Post.role == GarrisonRole.Lmg ? PlayerClass.Support : PlayerClass.Assault);
            }
        }
    }

    private void OnGUI()
    {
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

        float width = Mathf.Max(520f, promptStyle.CalcSize(new GUIContent(promptText)).x + 40f);
        Rect box = new Rect((GuiScale.Width - width) * 0.5f, GuiScale.Height * 0.62f, width, 40f);
        GuiScale.RoundedBox(box, new Color(0f, 0f, 0f, 0.55f), 6f);

        if (promptProgress > 0f)
        {
            GuiScale.RoundedBox(new Rect(box.x, box.yMax - 4f, box.width * promptProgress, 4f), new Color(0.85f, 0.78f, 0.55f, 0.95f), 2f);
        }

        GUI.Label(box, promptText, promptStyle);
    }
}
