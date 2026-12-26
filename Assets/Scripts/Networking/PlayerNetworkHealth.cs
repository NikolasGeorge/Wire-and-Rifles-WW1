using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PlayerLifeState : byte
{
    Alive = 0,
    Downed = 1,
    Dead = 2
}

// Server-authoritative health, downed, bleedout, give-up, and respawn for
// networked players. Practice dummies keep the original HealthComponent.
public class PlayerNetworkHealth : NetworkBehaviour
{
    [Header("Health")]
    public float maxHealth = 100f;

    [Header("Downed")]
    public bool useDownedState = true;
    [Tooltip("Second health pool granted on going down. Damage overflowing past 0 HP carries into it; burning through both in one hit (e.g. a 200-damage headshot) kills outright and skips the downed state.")]
    // Downed buffer: overflow past standing HP eats into this; 100 standing
    // + 50 buffer means 150+ total damage from full health is a no-revive
    // full kill.
    public float downedHealth = 50f;
    public float bleedOutTime = 30f;
    public float giveUpDelay = 5f;

    [Header("Revive")]
    public float reviveHealth = 50f;
    [Tooltip("Server-side validation range for a revive request. Keep a little above the interactor's revive distance.")]
    public float maxReviveDistance = 4.5f;

    [Header("Respawn")]
    public float respawnDelay = 3f;

    [Header("Spawn Protection")]
    [Tooltip("Seconds of invulnerability after spawning. Firing your weapon ends it early.")]
    public float spawnProtectionDuration = 4f;

    [Header("Hit Feedback")]
    public Color damageFlashColor = new Color(0.8f, 0.05f, 0.05f, 0.4f);
    public float damageFlashFadeTime = 0.45f;

    [Tooltip("Ignore health drops smaller than this so replication jitter can never read as a hit.")]
    public float damageFlashMinimum = 0.5f;

    [Header("Heal Feedback")]
    [Tooltip("Soft warm glow around the screen edges while healing. Should read as relief, not as a hit.")]
    public Color healFlashColor = new Color(1f, 0.96f, 0.78f, 0.32f);

    [Tooltip("Long enough that back-to-back heal ticks blend into one steady glow instead of strobing.")]
    public float healFlashFadeTime = 1.2f;

    [Header("Damage Direction")]
    public float damageDirectionDuration = 1.6f;
    public Color damageDirectionColor = new Color(1f, 0.25f, 0.2f, 0.9f);

    [Header("Downed Pose")]
    public Vector3 downedBodyLocalPosition = new Vector3(0f, 0.35f, 0f);
    public Vector3 downedBodyLocalEulerAngles = new Vector3(90f, 0f, 0f);
    public float downedCameraHeight = 0.5f;

    [Tooltip("Lay the downed body where it fits: away from walls (it turns to the side or the other way if a wall is " +
        "behind) and along a slope instead of sticking out of it.")]
    public bool placeDownedBody = true;

    [Tooltip("Room a lying body needs, feet to head, in metres.")]
    public float downedBodyLength = 1.7f;

    [Tooltip("Most the body tilts to follow a slope, in degrees.")]
    public float downedMaxTiltDegrees = 25f;

    // Sent the tick they change, not ten times a second like the rest: a hit was felt up to
    // a tenth of a second late. All three alike, they belong together.
    private readonly SyncVar<float> syncHealth = new SyncVar<float>(new SyncTypeSettings(AtOnce));
    private readonly SyncVar<PlayerLifeState> syncState = new SyncVar<PlayerLifeState>(new SyncTypeSettings(AtOnce));
    private readonly SyncVar<float> syncBleedOut = new SyncVar<float>(new SyncTypeSettings(AtOnce));

    // Not 0: Fish-Net takes that for "not set" and uses its own 0.1.
    public const float AtOnce = 0.01f;
    private const float BleedOutStep = 0.2f;

    // Name of the medic currently holding E on this downed player, or empty.
    // Only the downed player's own screen shows it.
    private readonly SyncVar<string> syncReviverName = new SyncVar<string>("");
    private float serverReviverSeenUntil;

    private PlayerNetworkSetup setup;
    private PlayerController playerController;
    private BoltActionRifle rifle;
    private PlayerTeam playerTeam;

    private Vector3 standingBodyLocalPosition;
    private Quaternion standingBodyLocalRotation;
    private Vector3 standingCameraLocalPosition;

    private float serverBleedOutRemaining;
    private float serverRespawnTimer;
    private float serverSpawnProtectedUntil;
    private float ownerSpawnTime;
    private float damageFlashStrength;
    private float healFlashStrength;

    // Recent damage sources, for the directional indicators.
    private readonly List<Vector3> damageDirections = new List<Vector3>();
    private readonly List<float> damageDirectionTimes = new List<float>();

    public PlayerLifeState State => syncState.Value;
    public bool IsDowned => State == PlayerLifeState.Downed;
    public bool IsDead => State == PlayerLifeState.Dead;
    public float CurrentHealth => syncHealth.Value;
    public bool IsWhole => syncHealth.Value >= maxHealth;
    public float BleedOutRemaining => syncBleedOut.Value;
    public float BleedOutProgress01 => bleedOutTime <= 0f ? 0f : Mathf.Clamp01(syncBleedOut.Value / bleedOutTime);
    public float DownedElapsed => IsDowned ? Mathf.Max(0f, bleedOutTime - syncBleedOut.Value) : 0f;

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        setup = GetComponent<PlayerNetworkSetup>();
        playerController = GetComponent<PlayerController>();
        rifle = GetComponent<BoltActionRifle>();
        playerTeam = GetComponent<PlayerTeam>();

        if (setup != null && setup.remoteBody != null)
        {
            standingBodyLocalPosition = setup.remoteBody.transform.localPosition;
            standingBodyLocalRotation = setup.remoteBody.transform.localRotation;
        }

        if (setup != null && setup.cameraRoot != null)
        {
            standingCameraLocalPosition = setup.cameraRoot.transform.localPosition;
        }

        syncState.OnChange += OnStateChanged;
        syncHealth.OnChange += OnHealthSynced;
        seenSince = Time.time;

        EnsureDownedMarker();
    }

    // The scene's practice dummies already carry a fully built DownedWorldMarker
    // hierarchy. Clone one under this player at runtime and rebind it, so the
    // prefab needs no hand-maintained marker copy.
    private void EnsureDownedMarker()
    {
        if (GetComponentInChildren<DownedWorldMarker>(true) != null)
        {
            return;
        }

        DownedWorldMarker template = null;

        foreach (DownedWorldMarker candidate in FindObjectsByType<DownedWorldMarker>(FindObjectsInactive.Include))
        {
            if (candidate.GetComponentInParent<PlayerNetworkHealth>() == null)
            {
                template = candidate;
                break;
            }
        }

        if (template == null)
        {
            return;
        }

        DownedWorldMarker marker = Instantiate(template.gameObject, transform).GetComponent<DownedWorldMarker>();
        marker.name = "DownedWorldMarker";
        marker.health = null;
        marker.playerHealth = this;
        marker.targetTeam = playerTeam;
        marker.localPlayerTeam = null;
        marker.playerCamera = null;
        marker.markerAnchor = null;
        marker.anchorOffset = new Vector3(0f, 0.7f, 0f);
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        syncHealth.Value = maxHealth;
        syncState.Value = PlayerLifeState.Alive;
        serverSpawnProtectedUntil = Time.time + spawnProtectionDuration;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        hereSince = Time.time;

        if (IsOwner)
        {
            ownerSpawnTime = Time.time;
            OwnerHud.For(this);

            // Bodies that went down before this player existed only ignored the
            // controllers present at that moment; extend that to this one.
            foreach (PlayerNetworkHealth other in FindObjectsByType<PlayerNetworkHealth>())
            {
                if (other != this && other.State != PlayerLifeState.Alive)
                {
                    other.SetBodyCollisionIgnored(true);
                }
            }
        }
    }

    // Leaving the game while downed would otherwise dodge the ticket the
    // bleedout was about to cost. Only a real client disconnect counts: a
    // server shutdown or a match restart despawns players too, and the Dead
    // state has already paid its ticket.
    public override void OnStopServer()
    {
        base.OnStopServer();

        if (syncState.Value == PlayerLifeState.Downed && Owner != null && Owner.Disconnecting
            && TeamTicketManager.Instance != null && playerTeam != null)
        {
            TeamTicketManager.Instance.ConsumeTickets(playerTeam.team, 1, gameObject.name + " left while downed");
        }
    }

    private const float FlinchDamage = 5f;

    private void OnHealthSynced(float previous, float next, bool asServer)
    {
        if (asServer)
        {
            return;
        }

        if (!IsOwner)
        {
            // Others see him flinch (small burning ticks do not count).
            if (previous - next >= FlinchDamage && syncState.Value == PlayerLifeState.Alive)
            {
                SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

                if (soldier != null)
                {
                    soldier.PlayHit();
                }
            }

        }
    }

    // What the owner feels of a change, looked at once a frame: his health and
    // his state come one after the other, and the pool of a man who goes down
    // may be larger than what he had left, which is no healing.
    private float feltHealth;
    private PlayerLifeState feltState;

    private void FeelHealthChange()
    {
        float change = syncHealth.Value - feltHealth;
        PlayerLifeState state = syncState.Value;
        bool fell = state != feltState && state != PlayerLifeState.Alive;
        feltHealth = syncHealth.Value;
        feltState = state;

        // The full health he arrives with.
        if (Time.time - ownerSpawnTime < 0.5f && change > 0f)
        {
            return;
        }

        // Thresholded so tiny replication deltas cannot masquerade as a hit
        // and fire the red flash while you are actually being healed.
        if (fell || -change >= damageFlashMinimum)
        {
            damageFlashStrength = 1f;
        }
        else if (change > 0f)
        {
            healFlashStrength = 1f;

            // Only real treatment gets a sound. The 1 HP/s passive regen
            // would otherwise chime once a second, forever.
            if (change >= 2f)
            {
                ProceduralAudio.PlayAt(ProceduralAudio.HealTick, transform.position, 0.4f);
            }
        }
    }

    // Damage with a known origin, so the victim can be shown where it came
    // from. Sources that have no meaningful position (bleedout, suicide)
    // just call ServerTakeDamage directly. by: DamageRules, never left out.
    public bool ServerTakeDamage(float damage, Vector3 sourcePosition, DamageType by)
    {
        Vector3 looks = transform.forward, to = sourcePosition - transform.position;
        bool killed = ServerTake(damage, by, DamageRules.IsBehind(looks.x, looks.z, to.x, to.z));

        if (IsServerInitialized && Owner != null)
        {
            TargetDamageFrom(Owner, sourcePosition);
        }

        return killed;
    }

    // Damage from another player (or yourself), so a death can be credited
    // on the scoreboard and in the kill feed. method is what the feed shows,
    // e.g. the weapon name.
    public bool ServerTakeDamage(float damage, Vector3 sourcePosition, PlayerNetworkSetup attacker, string method, DamageType by)
    {
        // Not "== null": his body may be gone by the time it lands.
        if (!ReferenceEquals(attacker, null) && ServerCanTakeDamage)
        {
            ServerNoteDamage(attacker, method);
            serverHitFrom = sourcePosition;
        }

        return ServerTakeDamage(damage, sourcePosition, by);
    }

    // Damage nobody fired: barbed wire, a fire you walked into yourself.
    public bool ServerTakeHazardDamage(float damage, string hazard, DamageType by)
    {
        if (ServerCanTakeDamage)
        {
            ServerNoteDamage(null, hazard);
        }

        return ServerTakeDamage(damage, by);
    }

    // Gas, breathed in without a mask. attacker: the officer who called it
    // down or the medic who threw it, for a man of the other side; null = nobody's kill.
    public bool ServerTakeGas(float damage, PlayerNetworkSetup attacker, string label = "Gas")
    {
        if (ServerCanTakeDamage)
        {
            ServerNoteDamage(attacker, label);
            serverHitFrom = transform.position;
            ServerPauseRegen(0f);
        }

        return ServerTakeDamage(damage, DamageType.Gas);
    }

    // A garrison soldier's round (GarrisonManager): no player gets the kill,
    // the feed shows the label, and the hit marker points at the window.
    public bool ServerTakeGarrisonDamage(float damage, Vector3 sourcePosition, string label)
    {
        if (ServerCanTakeDamage)
        {
            ServerNoteDamage(null, label, true);
            serverHitFrom = sourcePosition;
        }

        return ServerTakeDamage(damage, sourcePosition, DamageType.Bullet);
    }

    [TargetRpc]
    private void TargetDamageFrom(NetworkConnection connection, Vector3 sourcePosition)
    {
        damageDirections.Add(sourcePosition);
        damageDirectionTimes.Add(Time.time);
    }

    // Radial falloff mask built once and stretched over the screen:
    // transparent in the middle, solid at the edges. Generated rather than
    // authored so no texture asset has to be imported and wired up.
    private static Texture2D vignetteTexture;

    public static Texture2D VignetteTexture()
    {
        if (vignetteTexture != null)
        {
            return vignetteTexture;
        }

        const int size = 64;
        vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Distance from centre, 0 in the middle and 1 at the edges.
                float nx = x / (size - 1f) * 2f - 1f;
                float ny = y / (size - 1f) * 2f - 1f;
                float distance = Mathf.Sqrt(nx * nx + ny * ny) / Mathf.Sqrt(2f);

                // Nothing at all until well out from the centre, then a
                // smooth ramp into the corners.
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 1f, distance));
                vignetteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        vignetteTexture.Apply();
        return vignetteTexture;
    }

    // Red arcs around the crosshair pointing at whoever is hitting you.
    private void DrawDamageDirections()
    {
        Camera camera = setup != null && setup.cameraRoot != null
            ? setup.cameraRoot.GetComponentInChildren<Camera>()
            : null;

        for (int i = damageDirectionTimes.Count - 1; i >= 0; i--)
        {
            if (Time.time - damageDirectionTimes[i] > damageDirectionDuration)
            {
                damageDirectionTimes.RemoveAt(i);
                damageDirections.RemoveAt(i);
            }
        }

        if (camera == null || damageDirections.Count == 0)
        {
            return;
        }

        Vector2 center = new Vector2(GuiScale.Width * 0.5f, GuiScale.Height * 0.5f);
        Matrix4x4 savedMatrix = GUI.matrix;

        for (int i = 0; i < damageDirections.Count; i++)
        {
            Vector3 toSource = damageDirections[i] - transform.position;
            toSource.y = 0f;

            if (toSource.sqrMagnitude < 0.01f)
            {
                continue;
            }

            // Angle of the hit relative to where the player is facing, so the
            // marker sits where they need to turn.
            Vector3 forward = camera.transform.forward;
            forward.y = 0f;

            float angle = Vector3.SignedAngle(forward.normalized, toSource.normalized, Vector3.up);
            float age01 = Mathf.Clamp01((Time.time - damageDirectionTimes[i]) / damageDirectionDuration);

            Color color = damageDirectionColor;
            color.a *= 1f - age01;

            GUI.matrix = savedMatrix;
            GUIUtility.RotateAroundPivot(angle, center);

            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - 26f, center.y - 108f, 52f, 9f), Texture2D.whiteTexture);
        }

        GUI.matrix = savedMatrix;
        GUI.color = Color.white;
    }

    // Server-side: true when a hit landing now would actually do damage.
    // Attackers check this first so a spawn-protected or already-dead target
    // never produces a zero-damage hit marker.
    public bool ServerCanTakeDamage => IsServerInitialized
        && syncState.Value != PlayerLifeState.Dead
        && Time.time >= serverSpawnProtectedUntil;

    // The same as far as any client can tell.
    private float hereSince;
    public bool LooksHittable => State != PlayerLifeState.Dead && Time.time >= hereSince + spawnProtectionDuration;

    // He shot, on every screen: his protection is over (ServerCancelSpawnProtection).
    public void SeenShooting() => hereSince = float.NegativeInfinity;

    // Called by the rifle when the owner fires: shooting ends protection.
    public void ServerCancelSpawnProtection()
    {
        serverSpawnProtectedUntil = 0f;
    }

    // Owner-requested suicide (pause menu). Bypasses spawn protection and
    // both health pools, so it is always a full death.
    [ServerRpc]
    public void RequestSuicide()
    {
        serverSpawnProtectedUntil = 0f;

        // Redeploying cannot dodge a kill: whoever downed you, or hurt you
        // in the last few seconds, still gets it.
        DamageCredit recent = ServerRecentCredit();

        if (syncState.Value == PlayerLifeState.Downed)
        {
            serverLastCredit = null;
            serverLastDamageMethod = serverDownedMethod;
        }
        else if (recent != null && recent.ClientId != (Owner != null ? Owner.ClientId : -1))
        {
            serverLastDamageMethod = recent.Method;
        }
        else
        {
            ServerNoteDamage(setup, "Redeploy");
        }

        ServerTakeDamage(SurelyDead, DamageType.Certain);
    }

    // Of the last hit, what counted (DamageRules). For the hit marker.
    public float ServerLanded { get; private set; }

    // Enough for both his pools, with morphine in him too.
    private float SurelyDead => (maxHealth + downedHealth) / BoostRules.MorphineDamage + 100f;

    // Left the battlefield and stayed out, or fell out of the world
    // (BoundsWatch): always a full death, through spawn protection and the
    // downed state. Whoever hurt you in the last few seconds still gets the
    // kill, as with a redeploy; otherwise the kill feed shows the reason.
    public void ServerKillOutOfBounds(string reason)
    {
        if (!IsServerInitialized || syncState.Value == PlayerLifeState.Dead)
        {
            return;
        }

        serverSpawnProtectedUntil = 0f;
        DamageCredit recent = ServerRecentCredit();

        if (syncState.Value == PlayerLifeState.Downed)
        {
            serverLastCredit = null;
            serverLastDamageMethod = serverDownedMethod;
        }
        else if (recent != null && recent.ClientId != (Owner != null ? Owner.ClientId : -1))
        {
            serverLastDamageMethod = recent.Method;
        }
        else
        {
            serverLastCredit = null;
            ServerNoteDamage(null, reason);
        }

        Debug.Log("[Bounds] " + gameObject.name + ": " + reason + " at " + transform.position.ToString("0.0"));
        ServerTakeDamage(SurelyDead, DamageType.Certain);
    }

    // The dugout he was in has been blown up: through spawn protection too, there is no
    // way out of it. Whoever did it gets the kill, unless it was a mate of his.
    public void ServerBury(PlayerNetworkSetup attacker)
    {
        if (!IsServerInitialized || syncState.Value == PlayerLifeState.Dead)
        {
            return;
        }

        PlayerNetworkSetup own = GetComponent<PlayerNetworkSetup>();
        serverSpawnProtectedUntil = 0f;
        ServerNoteDamage(!ReferenceEquals(attacker, null) && own != null && attacker.ServerSide == own.AssignedTeam ? null : attacker, "Dugout");
        ServerTakeDamage(SurelyDead, DamageType.Certain);
    }

    // Burn (incendiary): a damage-over-time that lingers after leaving the
    // fire, plus halved healing while it lasts.
    private float serverBurnedUntil;
    private float serverBurnDps;
    private float burnDamageAccumulator;
    private float serverFlamesSince, serverFlamesAt = -99f;

    // Who lit this player up, so the DOT's damage still reports hit markers
    // to them. Null for self-inflicted burns.
    private PlayerNetworkSetup serverBurnSource;

    // Burning ground or a flamethrower's flames: worse the longer he stays in them (BurnRules).
    public void ServerIgnite(float damagePerSecond, float duration, PlayerNetworkSetup source = null)
    {
        if (setup != null && setup.EliteStats.FireProof)
        {
            return;
        }

        if (!BurnRules.InFlames(Time.time - serverFlamesAt)) serverFlamesSince = Time.time;
        serverFlamesAt = Time.time;
        serverBurnedUntil = Mathf.Max(serverBurnedUntil, Time.time + duration);
        serverBurnDps = Mathf.Max(serverBurnDps, damagePerSecond);
        serverBurnSource = source;

        // The fire lights him again every half second while he stands in it.
        if (IsServerInitialized && Time.time >= nextBurnShowAt)
        {
            nextBurnShowAt = Time.time + 0.5f;
            // No source: his own fire.
            ObserversBurning(duration, !ReferenceEquals(source, null) ? source.ServerSide : setup != null ? setup.AssignedTeam : Team.Neutral);
        }
    }

    private float nextBurnShowAt;

    // Everybody sees him in flames; he himself sees them lick up before his eyes, and his own
    // body burns once he is dead and can see it.
    [ObserversRpc]
    private void ObserversBurning(float seconds, Team whose)
    {
        if (IsOwner)
        {
            BurnView.Feed(this, seconds, whose);
        }

        BodyFireFx.Attach(transform, seconds, whose, () => State == PlayerLifeState.Alive);
        SoldierTracks.NoteBurn(setup, seconds, whose == Team.AlliedPowers);
    }

    [Header("Passive Regen")]
    public float passiveRegenPerSecond = 1f;
    private float regenAccumulator;

    // Suppression stops passive regen while it lasts and for 5 s after
    // (FieldKitRules); a bandage starts it again at once.
    private float serverRegenPausedUntil;

    public void ServerPauseRegen(float suppressedSeconds)
    {
        if (IsServerInitialized)
        {
            serverRegenPausedUntil = FieldKitRules.RegenPausedUntil(Time.time, serverRegenPausedUntil, suppressedSeconds);
        }
    }

    // Bandages (PlayerNetworkSetup.RequestUseBandage): so much, a little every second, and
    // regen runs again from this moment even if rounds are still cracking past
    // (the next near miss pauses it again).
    private float serverBandageLeft;
    private float bandageAccumulator;

    private void ServerRunBandage()
    {
        if (serverBandageLeft <= 0f)
        {
            return;
        }

        if (syncState.Value != PlayerLifeState.Alive)
        {
            serverBandageLeft = 0f;
            bandageAccumulator = 0f;
            return;
        }

        float left = FieldKitRules.BandageLeft(serverBandageLeft, Time.deltaTime);
        bandageAccumulator += serverBandageLeft - left;
        serverBandageLeft = left;

        // In whole points; what is over at the end goes too.
        if (bandageAccumulator >= 1f || left <= 0f)
        {
            float points = left <= 0f ? bandageAccumulator : Mathf.Floor(bandageAccumulator);
            bandageAccumulator -= points;
            ServerHeal(points);
        }
    }

    public bool ServerBandageStillWorks => FieldKitRules.BandageStillWorks(serverBandageLeft);

    public void ServerBandage()
    {
        if (!IsServerInitialized || syncState.Value != PlayerLifeState.Alive)
        {
            return;
        }

        serverBandageLeft = FieldKitRules.BandageOverTime;
        serverRegenPausedUntil = 0f;
        regenAccumulator = 0f;
    }

    // Server-side healing from med crates. Only tops up living players.
    public void ServerHeal(float amount)
    {
        if (!IsServerInitialized || syncState.Value != PlayerLifeState.Alive)
        {
            return;
        }

        if (Time.time < serverBurnedUntil)
        {
            amount *= 0.5f;
        }

        if (IsWhole)
        {
            return;
        }

        syncHealth.Value = Mathf.Min(maxHealth, syncHealth.Value + amount);
    }

    private void Update()
    {
        if (IsServerInitialized)
        {
            ServerRunBandage();

            // Small passive regen, applied in whole points once per second
            // (goes through ServerHeal so the burn debuff halves it). Not
            // while suppressed or for a few seconds after.
            if (!FieldKitRules.RegenRuns(Time.time, serverRegenPausedUntil))
            {
                regenAccumulator = 0f;
            }
            else if (syncState.Value == PlayerLifeState.Alive && !IsWhole)
            {
                regenAccumulator += passiveRegenPerSecond * Time.deltaTime;

                if (regenAccumulator >= 1f)
                {
                    regenAccumulator -= 1f;
                    ServerHeal(1f);
                }
            }

            // Burn DOT: keeps ticking for its full duration after leaving
            // the fire, in half-second bites.
            if (syncState.Value == PlayerLifeState.Alive && Time.time < serverBurnedUntil && serverBurnDps > 0f)
            {
                burnDamageAccumulator += BurnRules.DamagePerSecond(serverBurnDps, Time.time - serverFlamesSince, Time.time - serverFlamesAt) * Time.deltaTime;

                if (burnDamageAccumulator >= serverBurnDps * 0.5f)
                {
                    float burnTick = burnDamageAccumulator;
                    burnDamageAccumulator = 0f;

                    bool landed = ServerCanTakeDamage;

                    if (landed)
                    {
                        ServerNoteDamage(serverBurnSource, "Fire");
                    }

                    bool killed = ServerTakeDamage(burnTick, DamageType.Fire);

                    if (landed && serverBurnSource != null)
                    {
                        serverBurnSource.ServerReportHit(ServerLanded, killed, false);
                    }
                }
            }
            else if (Time.time >= serverBurnedUntil)
            {
                serverBurnDps = 0f;
                burnDamageAccumulator = 0f;
                serverBurnSource = null;
            }

            ServerUpdate();
        }

        if (IsOwner)
        {
            OwnerUpdate();
            FeelHealthChange();

            // The controller is disabled while incapacitated; keep the body
            // falling so a player downed mid-air reaches the ground.
            if (syncState.Value != PlayerLifeState.Alive && playerController != null)
            {
                playerController.ApplyIncapacitatedGravity(Time.deltaTime);

                // Those who have come since, and Unity forgets it for a
                // collider that was switched off and on.
                if (Time.time >= nextCollisionCheck)
                {
                    SetBodyCollisionIgnored(true);
                }
            }

            if (damageFlashStrength > 0f)
            {
                damageFlashStrength = Mathf.MoveTowards(
                    damageFlashStrength, 0f, Time.deltaTime / Mathf.Max(0.05f, damageFlashFadeTime));
            }

            if (healFlashStrength > 0f)
            {
                healFlashStrength = Mathf.MoveTowards(
                    healFlashStrength, 0f, Time.deltaTime / Mathf.Max(0.05f, healFlashFadeTime));
            }
        }
    }

    // ---- Server ----

    private void ServerUpdate()
    {
        // The medic's client refreshes this a few times a second while the
        // key is held; it lapses on its own when they let go, look away,
        // die or disconnect.
        if (!string.IsNullOrEmpty(syncReviverName.Value)
            && (Time.time > serverReviverSeenUntil || syncState.Value != PlayerLifeState.Downed))
        {
            syncReviverName.Value = "";
        }

        if (syncState.Value == PlayerLifeState.Downed)
        {
            serverBleedOutRemaining -= Time.deltaTime;

            if (syncBleedOut.Value - serverBleedOutRemaining >= BleedOutStep || serverBleedOutRemaining <= 0f)
            {
                syncBleedOut.Value = Mathf.Max(0f, serverBleedOutRemaining);
            }

            if (serverBleedOutRemaining <= 0f)
            {
                ServerFullDie("Bleedout");
            }
        }
        else if (syncState.Value == PlayerLifeState.Dead)
        {
            serverRespawnTimer -= Time.deltaTime;

            if (serverRespawnTimer <= 0f)
            {
                ServerRespawn();
            }
        }
    }

    // Returns true when this damage fully killed the player. While downed,
    // health holds the downed pool. Overflow damage past 0 HP carries into
    // that pool, so a single hit strong enough to burn through both pools
    // kills outright and skips the downed state.
    public bool ServerTakeDamage(float damage, DamageType by) => ServerTake(damage, by, false);

    private bool ServerTake(float damage, DamageType by, bool behind)
    {
        EliteKind elite = setup != null ? setup.Elite : EliteKind.None;

        // On the ground his armour is no help to him: he is finished like anybody else.
        if (syncState.Value != PlayerLifeState.Downed)
        {
            damage *= DamageRules.OnMan(by, elite, behind);
        }

        ServerLanded = damage;

        if (!IsServerInitialized || damage <= 0f)
        {
            return false;
        }

        if (syncState.Value == PlayerLifeState.Dead)
        {
            return false;
        }

        if (Time.time < serverSpawnProtectedUntil)
        {
            return false;
        }

        if (syncState.Value == PlayerLifeState.Downed)
        {
            float remainingPool = syncHealth.Value - damage;

            if (remainingPool <= 0f)
            {
                ServerTellWhoFinished();
                ServerFullDie("Finished while downed");
                return true;
            }

            syncHealth.Value = remainingPool;
            return false;
        }

        float blow = damage; // as the one who dealt it sees it

        if (setup != null)
        {
            damage = BoostRules.Damage(damage, setup.OnMorphine);

            if (DamageRules.OnlyDowns(by, elite, setup.OnMorphine))
            {
                damage = Mathf.Min(damage, syncHealth.Value + downedHealth * 0.5f);
            }
        }

        float newHealth = syncHealth.Value - damage;

        if (newHealth > 0f)
        {
            syncHealth.Value = newHealth;
            return false;
        }

        ServerNoteTakedown();
        ServerTellWhoDidIt(!useDownedState || downedHealth + newHealth <= 0f, blow);

        if (!useDownedState)
        {
            syncHealth.Value = 0f;
            ServerFullDie("Killed");
            return true;
        }

        float overflow = -newHealth;
        float downedPool = downedHealth - overflow;

        if (downedPool <= 0f)
        {
            syncHealth.Value = 0f;
            ServerFullDie("Overkill");
            return true;
        }

        syncHealth.Value = downedPool;
        serverDownedAt = Time.time;
        ServerEnterDowned();
        return false;
    }

    private void ServerEnterDowned()
    {
        serverDownedCredit = ServerRecentCredit();
        serverDownedMethod = serverLastDamageMethod;
        serverBleedOutRemaining = bleedOutTime;
        syncBleedOut.Value = bleedOutTime;
        syncState.Value = PlayerLifeState.Downed;

        SetTeamDownedFlag(true);
    }

    private void ServerFullDie(string reason)
    {
        if (syncState.Value == PlayerLifeState.Dead)
        {
            return;
        }

        bool pushed = serverPushAt == Time.time;
        ObserversDied(pushed ? serverPush : Vector3.zero, pushed && serverPushHead, BodySync.NextBody());

        syncState.Value = PlayerLifeState.Dead;
        syncHealth.Value = 0f;
        syncBleedOut.Value = 0f;
        serverRespawnTimer = respawnDelay;

        // Dead bodies must not count as objective presence: keep the
        // incapacitated flag set until the corpse despawns.
        SetTeamDownedFlag(true);

        Debug.Log(gameObject.name + " died. Reason: " + reason);

        ServerReportDeath(reason == "Bleedout" || reason == "Gave up");

        if (TeamTicketManager.Instance != null && playerTeam != null)
        {
            TeamTicketManager.Instance.ConsumeTickets(playerTeam.team, 1, gameObject.name + " death");
        }
    }

    // ---- Kill credit ----
    // Who gets the kill. Names and ids are copied when the damage lands, so
    // the credit survives the attacker dying and despawning during a long
    // bleedout.

    [Header("Kill Credit")]
    [Tooltip("A player who hurt you this recently gets the kill if something else (wire, fire, a fall) finishes you.")]
    public float killCreditSeconds = 10f;

    private sealed class DamageCredit
    {
        public int ClientId;
        public string Name;
        public Team Team;
        public string Method;
        public float Time;
    }

    private DamageCredit serverLastCredit;
    private string serverLastDamageMethod;
    private DamageCredit serverDownedCredit;
    private string serverDownedMethod;

    private void ServerNoteDamage(PlayerNetworkSetup attacker, string method, bool garrison = false)
    {
        serverLastDamageMethod = method;
        // Of an attacker whose body is gone only the plain fields are left (see
        // ServerClientId), and he compares as null.
        bool byPlayer = !ReferenceEquals(attacker, null);
        serverHitBy = attacker;
        serverHitByGarrison = garrison;
        serverHitByEnemy = garrison || (byPlayer && setup != null && attacker.ServerSide != setup.AssignedTeam);
        serverHitAt = Time.time;

        if (!byPlayer || !attacker.ServerStillPlays)
        {
            return;
        }

        serverLastCredit = new DamageCredit
        {
            ClientId = attacker.ServerClientId,
            Name = attacker.ServerName,
            Team = attacker.ServerSide,
            Method = method,
            Time = Time.time
        };
    }

    // The damage landing right now, for the photograph below.
    private PlayerNetworkSetup serverHitBy;
    private bool serverHitByEnemy;
    private bool serverHitByGarrison;
    private float serverHitAt = -1f;
    private Vector3 serverHitFrom; // where it came from: a garrison soldier's window, a blast

    // An enemy has just brought him down in a live round: every client takes a
    // picture of it (KillPhotos), the last one goes on the front page. Before
    // the state changes, as his death may be the one that ends the round.
    private void ServerNoteTakedown()
    {
        if (serverHitByEnemy && serverHitAt == Time.time && RoundRules.CountsTickets(TeamTicketManager.Phase))
        {
            ObserversTakenDown(serverHitBy != null ? serverHitBy.NetworkObject : null,
                ReferenceEquals(serverHitBy, null) ? null : serverHitBy.ServerPhotoName, serverHitByGarrison, serverHitFrom,
                KillFilmRules.CauseOf(serverLastDamageMethod));
        }
    }

    // The player who did it reads whom he got (KillText), in the warm-up too.
    private float serverDownedAt = -99f;

    // Somebody finished him on the ground.
    private void ServerTellWhoFinished()
    {
        Medal medal = KillTextRules.MedalForFinishing(Time.time - serverDownedAt);

        if (medal == Medal.None || setup == null || !serverHitByEnemy || serverHitByGarrison || serverHitAt != Time.time)
        {
            return;
        }

        PlayerNetworkSetup who = PlayerNetworkSetup.ServerBodyOf(serverHitBy);

        if (who != null)
        {
            who.ServerTellTakedown(setup.PlayerName, true, false, medal);
        }
    }

    private void ServerTellWhoDidIt(bool dead, float blow)
    {
        if (setup != null)
        {
            if (serverHitByEnemy && serverHitAt == Time.time) PlayerSuppression.ServerTellWhoPinned(setup, serverHitBy);
            setup.ServerForgetWhoPinned();
        }

        if (serverHitByEnemy && !serverHitByGarrison && serverHitAt == Time.time && setup != null)
        {
            PlayerNetworkSetup who = PlayerNetworkSetup.ServerBodyOf(serverHitBy);

            if (who != null)
            {
                who.ServerTellTakedown(setup.PlayerName, dead, serverPushHead && serverPushAt == Time.time, KillTextRules.MedalFor(blow, dead));
            }

            if (serverLastDamageMethod == MortarRules.KillLabel && FortificationManager.Instance != null)
            {
                FortificationManager.Instance.ServerTellSpotters(setup.PlayerName);
            }
        }
    }

    [ObserversRpc]
    private void ObserversTakenDown(NetworkObject killer, string killerName, bool garrison, Vector3 from, KillCause cause)
    {
        if (setup != null)
        {
            KillPhotos.Report(this, setup.AssignedTeam, killer != null ? killer.GetComponent<PlayerNetworkSetup>() : null,
                killerName, garrison ? from : (Vector3?)null, cause, from);
        }
    }

    // His own soldier, hidden from him when he fell, falls now that it is
    // shown to the camera. False = not down yet as far as this client knows.
    public bool FallForPhoto()
    {
        return State != PlayerLifeState.Alive && soldierModel != null && (StartRagdoll() || StartFall());
    }

    // How hard the damage landing right now throws his body, should it kill him
    // (SoldierRagdoll.PushFor). Before ServerTakeDamage.
    private Vector3 serverPush;
    private bool serverPushHead;
    private float serverPushAt = -1f;

    public void ServerNotePush(Vector3 push, bool head)
    {
        serverPush = push;
        serverPushHead = head;
        serverPushAt = Time.time;
    }

    private DamageCredit ServerRecentCredit()
    {
        return serverLastCredit != null && Time.time - serverLastCredit.Time <= killCreditSeconds
            ? serverLastCredit
            : null;
    }

    // Bleeding out credits whoever put you down, even if someone else shot
    // the body since. Being finished credits the finisher.
    private void ServerReportDeath(bool bledOut)
    {
        DamageCredit recent = ServerRecentCredit();
        DamageCredit credit = bledOut ? serverDownedCredit ?? recent : recent ?? serverDownedCredit;

        string method = bledOut ? serverDownedMethod : serverLastDamageMethod;

        if (credit != null && string.IsNullOrEmpty(method))
        {
            method = credit.Method;
        }

        if (bledOut && credit == null && string.IsNullOrEmpty(method))
        {
            method = "Bled out";
        }

        KillReport report = new KillReport
        {
            VictimClientId = Owner != null && Owner.IsValid ? Owner.ClientId : -1,
            VictimName = setup != null ? setup.PlayerName : gameObject.name,
            VictimTeam = playerTeam != null ? playerTeam.team : Team.Neutral,
            KillerClientId = credit != null ? credit.ClientId : -1,
            KillerName = credit != null ? credit.Name : null,
            KillerTeam = credit != null ? credit.Team : Team.Neutral,
            Method = method
        };

        if (MortarRules.GivesItselfAway(method, report.KillerTeam, report.VictimTeam) && FortificationManager.Instance != null)
        {
            FortificationManager.Instance.ServerShowMortarTo(Owner, report.KillerClientId);
        }

        serverLastCredit = null;
        serverLastDamageMethod = null;
        serverDownedCredit = null;
        serverDownedMethod = null;

        if (TeamTicketManager.Instance != null)
        {
            TeamTicketManager.Instance.ServerRecordDeath(report);

            if (setup != null)
            {
                TeamTicketManager.Instance.ServerRecordFallen(transform.position, setup.AssignedTeam,
                    setup.AssignedClass, setup.SoldierSeed, setup.PlayerName);
            }
        }
    }

    private void ServerRespawn()
    {
        // Despawn instead of respawning in place: the owner drops back to the
        // class selection screen and requests a fresh spawn from there.
        Despawn();
    }

    // Server-side helper for class stats applied right after spawn.
    public void ServerResetHealthToMax()
    {
        if (IsServerInitialized && syncState.Value == PlayerLifeState.Alive)
        {
            syncHealth.Value = maxHealth;
        }
    }

    // Client-side eligibility check used by ReviveInteractor before it shows
    // the prompt. The server re-validates everything in ServerRequestRevive.
    public bool CanBeRevivedBy(PlayerTeam reviverTeam)
    {
        if (!IsDowned || IsOwner)
        {
            return false;
        }

        if (reviverTeam == null || reviverTeam.team == Team.Neutral)
        {
            return false;
        }

        return playerTeam != null && playerTeam.team == reviverTeam.team;
    }

    // Called on the reviver's client while hold-E is in progress, so the
    // downed player can see help is on the way.
    public void ReportReviveHold()
    {
        ServerReportReviveHold();
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerReportReviveHold(NetworkConnection sender = null)
    {
        if (syncState.Value != PlayerLifeState.Downed || sender == null || sender.FirstObject == null)
        {
            return;
        }

        NetworkObject reviverObject = sender.FirstObject;
        PlayerNetworkSetup reviverSetup = reviverObject.GetComponent<PlayerNetworkSetup>();
        PlayerNetworkHealth reviverHealth = reviverObject.GetComponent<PlayerNetworkHealth>();

        if (reviverSetup == null || playerTeam == null || reviverSetup.AssignedTeam != playerTeam.team
            || (reviverHealth != null && reviverHealth.State != PlayerLifeState.Alive)
            || !PlayerClasses.Get(reviverSetup.AssignedClass).canRevive
            || Vector3.Distance(reviverObject.transform.position, transform.position) > maxReviveDistance + 1f)
        {
            return;
        }

        serverReviverSeenUntil = Time.time + 0.75f;

        string reviverName = string.IsNullOrEmpty(reviverSetup.PlayerName) ? PlayerNameRules.Fallback : reviverSetup.PlayerName;

        if (syncReviverName.Value != reviverName)
        {
            syncReviverName.Value = reviverName;
        }
    }

    // Called on the reviver's client after their hold-E completes. This runs
    // on the DOWNED player's object, so ownership cannot be required.
    public void RequestRevive()
    {
        ServerRequestRevive();
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerRequestRevive(NetworkConnection sender = null)
    {
        if (syncState.Value != PlayerLifeState.Downed)
        {
            return;
        }

        if (sender == null || sender.FirstObject == null)
        {
            return;
        }

        NetworkObject reviverObject = sender.FirstObject;

        PlayerTeam reviverTeam = reviverObject.GetComponent<PlayerTeam>();

        if (reviverTeam == null || playerTeam == null || reviverTeam.team != playerTeam.team)
        {
            return;
        }

        PlayerNetworkHealth reviverHealth = reviverObject.GetComponent<PlayerNetworkHealth>();

        if (reviverHealth != null && reviverHealth.State != PlayerLifeState.Alive)
        {
            return;
        }

        float distance = Vector3.Distance(reviverObject.transform.position, transform.position);

        if (distance > maxReviveDistance)
        {
            return;
        }

        // Only medics can revive players, and they restore full health.
        PlayerNetworkSetup reviverSetup = reviverObject.GetComponent<PlayerNetworkSetup>();

        if (reviverSetup == null || !PlayerClasses.Get(reviverSetup.AssignedClass).canRevive)
        {
            return;
        }

        ServerRevive(maxHealth);

        if (TeamTicketManager.Instance != null)
        {
            TeamTicketManager.Instance.ServerRecordRevive(sender.ClientId);
        }
    }

    private void ServerRevive(float restoredHealth)
    {
        serverDownedCredit = null;
        serverDownedMethod = null;
        serverBleedOutRemaining = 0f;
        syncBleedOut.Value = 0f;
        syncHealth.Value = Mathf.Clamp(restoredHealth, 1f, maxHealth);
        syncState.Value = PlayerLifeState.Alive;

        SetTeamDownedFlag(false);

        Debug.Log(gameObject.name + " revived with " + syncHealth.Value + " HP.");
    }

    [ServerRpc]
    private void ServerGiveUp()
    {
        if (syncState.Value != PlayerLifeState.Downed)
        {
            return;
        }

        float downedElapsed = bleedOutTime - serverBleedOutRemaining;

        if (downedElapsed < giveUpDelay * 0.9f)
        {
            return;
        }

        ServerFullDie("Gave up");
    }

    private void SetTeamDownedFlag(bool downed)
    {
        if (playerTeam != null)
        {
            playerTeam.isDowned = downed;
        }
    }

    // ---- Owner ----

    private void OwnerUpdate()
    {
        if (!IsDowned || Keyboard.current == null)
        {
            return;
        }

        if (GameSettings.Pressed(GameAction.Reload) && DownedElapsed >= giveUpDelay)
        {
            ServerGiveUp();
        }
    }

    private static GUIStyle barTitleStyle, barNumberStyle;
    private (int, int) barNumbers;
    private string barText;

    // From OwnerHud, for the owner alone.
    public void DrawHud()
    {
        GuiScale.Begin();

        // Healing reads as a warm glow around the EDGES only — the centre of
        // the screen stays completely clear so it never sits between you and
        // what you are aiming at.
        if (healFlashStrength > 0f)
        {
            Color glow = healFlashColor;
            glow.a *= healFlashStrength;
            GUI.color = glow;
            GUI.DrawTexture(new Rect(0f, 0f, GuiScale.Width, GuiScale.Height), VignetteTexture());
            GUI.color = Color.white;
        }

        if (damageFlashStrength > 0f)
        {
            Color flash = damageFlashColor;
            flash.a *= damageFlashStrength;
            GUI.color = flash;
            GUI.DrawTexture(new Rect(0f, 0f, GuiScale.Width, GuiScale.Height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // On fire: the edges glow, unsteadily.
        if (BurnView.Heat > 0f)
        {
            Color glow = BurnView.Glow;
            GUI.color = new Color(glow.r, glow.g, glow.b, BurnView.Heat * (0.62f + 0.3f * Mathf.PerlinNoise(Time.time * 9f, 0.7f)));
            GUI.DrawTexture(new Rect(0f, 0f, GuiScale.Width, GuiScale.Height), VignetteTexture());
            GUI.color = Color.white;
        }

        DrawDamageDirections();
        DrawHealthBar();

        if (State == PlayerLifeState.Alive)
        {
            float protectedRemaining = spawnProtectionDuration - (Time.time - ownerSpawnTime);

            if (protectedRemaining > 0f)
            {
                GUIStyle protectionStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 17,
                    fontStyle = FontStyle.Bold
                });
                protectionStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);

                // Below the objective markers and their percentages.
                GUI.Label(new Rect(0f, GuiScale.Height * 0.225f, GuiScale.Width, 30f),
                    "SPAWN PROTECTION " + Mathf.CeilToInt(protectedRemaining) + "s", protectionStyle);
            }
        }

        if (!IsDowned)
        {
            return;
        }

        GUIStyle style = GuiFonts.Heading(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 26,
            fontStyle = FontStyle.Bold
        });
        style.normal.textColor = new Color(1f, 0.3f, 0.25f);

        string text = "YOU ARE DOWN\nBleeding out in " + Mathf.CeilToInt(BleedOutRemaining) + "s";

        float giveUpAvailableIn = giveUpDelay - DownedElapsed;

        if (giveUpAvailableIn <= 0f)
        {
            text += "\nPress " + GameSettings.ShortName(GameAction.Reload) + " to give up";
        }
        else
        {
            text += "\nGive up available in " + Mathf.CeilToInt(giveUpAvailableIn) + "s";
        }

        GUI.Label(new Rect(0f, GuiScale.Height * 0.55f, GuiScale.Width, 120f), text, style);

        string reviverName = syncReviverName.Value;

        if (!string.IsNullOrEmpty(reviverName))
        {
            GUIStyle reviveStyle = new GUIStyle(style) { fontSize = 22 };
            reviveStyle.normal.textColor = new Color(0.45f, 1f, 0.5f);

            GUI.Label(new Rect(0f, GuiScale.Height * 0.55f - 44f, GuiScale.Width, 36f),
                "BEING REVIVED BY " + reviverName.ToUpper(), reviveStyle);
        }
    }

    // Bottom-left health panel: a cross badge, the number, and a segmented
    // bar with a pale trail showing the last hit before it drains away. Low
    // health pulses the badge. While downed it shows the remaining downed pool.
    // GuiScale units from the bottom of the screen to the panel's top, so
    // other bottom-left text can sit above it.
    public const float HealthPanelTop = 104f;

    private float healthTrail01 = 1f;
    private float healthTrailDelay;
    private float lastHealthFill01 = 1f;

    private void DrawHealthBar()
    {
        if (IsDead)
        {
            return;
        }

        float maxPool = IsDowned ? downedHealth : maxHealth;
        float fill01 = maxPool <= 0f ? 0f : Mathf.Clamp01(CurrentHealth / maxPool);

        if (Event.current.type == EventType.Repaint)
        {
            if (fill01 < lastHealthFill01 - 0.0001f)
            {
                healthTrailDelay = 0.45f;
            }

            lastHealthFill01 = fill01;

            if (fill01 >= healthTrail01)
            {
                healthTrail01 = fill01;
            }
            else if ((healthTrailDelay -= Time.unscaledDeltaTime) <= 0f)
            {
                healthTrail01 = Mathf.MoveTowards(healthTrail01, fill01, Time.unscaledDeltaTime * 0.6f);
            }
        }

        const float width = 400f;
        const float height = 76f;
        const float x = 28f;
        float y = GuiScale.Height - HealthPanelTop;
        bool low = !IsDowned && fill01 <= 0.3f;
        float pulse = low ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f) : 0f;

        Color healthy = new Color(0.36f, 0.78f, 0.36f, 0.95f);
        Color hurt = new Color(0.92f, 0.64f, 0.2f, 0.95f);
        Color critical = new Color(0.92f, 0.22f, 0.18f, 0.95f);
        Color barColour = IsDowned
            ? new Color(0.95f, 0.45f, 0.15f, 0.95f)
            : fill01 > 0.6f ? Color.Lerp(hurt, healthy, (fill01 - 0.6f) / 0.4f) : Color.Lerp(critical, hurt, (fill01 - 0.3f) / 0.3f);

        // Panel with a faint outline.
        Rect panel = new Rect(x, y, width, height);
        GuiScale.RoundedBox(panel, new Color(0.05f, 0.06f, 0.05f, 0.62f), 10f);
        GuiScale.RoundedBox(panel, new Color(1f, 1f, 1f, 0.08f), 10f, 1.5f);

        if (setup != null)
        {
            setup.DrawBoosts(panel.xMax + 10f, panel.yMax);
        }

        // Cross badge.
        Rect badge = new Rect(x + 11f, y + 11f, 54f, 54f);
        GuiScale.RoundedBox(badge, Color.Lerp(barColour, Color.white, pulse * 0.4f), 9f);
        const float arm = 11f;
        const float length = 34f;
        GuiScale.RoundedBox(new Rect(badge.center.x - arm * 0.5f, badge.center.y - length * 0.5f, arm, length), Color.white, 2f);
        GuiScale.RoundedBox(new Rect(badge.center.x - length * 0.5f, badge.center.y - arm * 0.5f, length, arm), Color.white, 2f);

        float left = badge.xMax + 14f;
        float barWidth = x + width - 16f - left;

        // Made once: a style a frame was garbage all match long.
        if (barTitleStyle == null)
        {
            barTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            barTitleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
            barNumberStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, richText = true };
            barNumberStyle.normal.textColor = Color.white;
        }

        GUI.Label(new Rect(left, y + 8f, barWidth, 22f), IsDowned ? "DOWNED  -  BLEEDING OUT" : "HEALTH", barTitleStyle);

        (int, int) numbers = (Mathf.CeilToInt(CurrentHealth), Mathf.CeilToInt(maxPool));

        if (barNumbers != numbers || barText == null)
        {
            barNumbers = numbers;
            barText = "<size=28><b>" + numbers.Item1 + "</b></size><size=14>  / " + numbers.Item2 + "</size>";
        }

        GUI.Label(new Rect(left, y + 2f, barWidth, 34f), barText, barNumberStyle);

        // Segmented bar: dark track, pale trail of the last hit, the fill
        // with a highlight along its top, and quarter marks.
        Rect bar = new Rect(left, y + height - 28f, barWidth, 16f);
        GuiScale.RoundedBox(bar, new Color(0f, 0f, 0f, 0.6f), 5f);

        if (healthTrail01 > fill01)
        {
            GuiScale.RoundedBox(new Rect(bar.x, bar.y, bar.width * healthTrail01, bar.height), new Color(1f, 0.92f, 0.8f, 0.55f), 5f);
        }

        if (fill01 > 0f)
        {
            Rect filled = new Rect(bar.x, bar.y, bar.width * fill01, bar.height);
            GuiScale.RoundedBox(filled, barColour, 5f);
            GuiScale.RoundedBox(new Rect(filled.x + 2f, filled.y + 2f, filled.width - 4f, filled.height * 0.3f), new Color(1f, 1f, 1f, 0.18f), 2f);
        }

        for (int quarter = 1; quarter < 4; quarter++)
        {
            GUI.DrawTexture(new Rect(bar.x + bar.width * quarter * 0.25f - 1f, bar.y, 2f, bar.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.45f), 0f, 0f);
        }
    }

    // ---- All clients: visuals from replicated state ----

    private void OnStateChanged(PlayerLifeState previous, PlayerLifeState next, bool asServer)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("down, dead or up");
        if (asServer)
        {
            // The host applies visuals through its client callback; a dedicated
            // server has nothing to show. Team capture flags are set separately.
            return;
        }

        if (next != PlayerLifeState.Alive && setup != null)
        {
            setup.EnsureBody();
        }

        // Before he is shown falling.
        if (next != PlayerLifeState.Alive && IsOwner && MortarCrew.Local != null)
        {
            MortarCrew.Local.Leave();
        }

        clientSeesDead = next == PlayerLifeState.Dead;
        diedDown = next == PlayerLifeState.Dead && previous == PlayerLifeState.Downed;

        if (next == PlayerLifeState.Alive)
        {
            deathPush = null;
            deathBody = 0;

            if (ragdoll != null)
            {
                ragdoll.Stop();
                ragdoll = null;
            }

            if (DeathView.Of(setup))
            {
                DeathView.End();
                setup.ShowOwnBody(false);
            }
        }
        else if (next == PlayerLifeState.Dead && IsOwner)
        {
            ShowOwnDeath(diedDown);
        }

        ApplyDownedVisuals(next != PlayerLifeState.Alive);
        StartRagdoll(); // dead now, and was lying there already

        // Client-side team flag so capture eligibility looks right everywhere.
        // Dead counts as incapacitated too, so corpses never contest a zone.
        if (playerTeam != null)
        {
            playerTeam.isDowned = next != PlayerLifeState.Alive;
        }

        if (previous == PlayerLifeState.Dead && next == PlayerLifeState.Alive && IsOwner && setup != null)
        {
            setup.MoveOwnerToTeamSpawn();
        }

        if (next == PlayerLifeState.Alive && setup != null)
        {
            setup.RestoreHelmet();
        }

        // Whoever got him up has bound his wound: it shows for the rest of this life.
        if (previous == PlayerLifeState.Downed && next == PlayerLifeState.Alive && setup != null && FindSoldierModel())
        {
            SoldierKit.Bandage(soldierModel.gameObject, soldierModel.GetComponentInChildren<Animator>(true), setup.AssignedTeam, setup.SoldierSeed);
        }
    }

    private Transform soldierModel;
    private Vector3 modelStandingLocalPosition;
    private Quaternion modelStandingLocalRotation;
    private bool modelPoseCached;

    // Downed body placement (clients only): re-placed when the body moves,
    // e.g. a player downed mid-air landing.
    private const float DownedPlacementCheckSeconds = 0.2f;
    private const float DownedPlacementMoveThreshold = 0.2f;
    private const float FallTurnSeconds = 0.45f;

    private readonly float[] placementClearances = new float[4];

    // The fall clip playing (-1 = none: the rig is tipped over as a whole),
    // and the turn and tilt that fit it to the room and the ground.
    private SoldierAnimationDriver fallDriver;
    private int fall = -1;
    private Quaternion fallFrom;
    private Quaternion fallTo;
    private float fallTurnStarted;
    private bool fallTurning;
    private float seenSince;

    private bool downedBodyLaid;
    private Vector3 downedPlacedAt;
    private float nextDownedPlacementCheck;

    private void LateUpdate()
    {
        if (fallTurning && soldierModel != null)
        {
            float t = Mathf.Clamp01((Time.time - fallTurnStarted) / FallTurnSeconds);
            soldierModel.localRotation = Quaternion.Slerp(fallFrom, fallTo, t * t * (3f - 2f * t));
            fallTurning = t < 1f;
        }

        if (!downedBodyLaid || soldierModel == null || ragdoll != null || Time.time < nextDownedPlacementCheck)
        {
            return;
        }

        nextDownedPlacementCheck = Time.time + DownedPlacementCheckSeconds;

        if ((transform.position - downedPlacedAt).sqrMagnitude > DownedPlacementMoveThreshold * DownedPlacementMoveThreshold)
        {
            LayDownedBody();
        }
    }

    // Lies the soldier rig down: backwards from where the player faced if
    // there is room, otherwise the other way or to a side, then tilted to
    // follow the ground between feet and head. Visual only; each client
    // works it out from the same position and world.
    private void LayDownedBody()
    {
        downedPlacedAt = transform.position;

        if (fall >= 0)
        {
            FitFall(false);
            return;
        }

        Quaternion lying = modelStandingLocalRotation * Quaternion.Euler(-90f, 0f, 0f);

        if (!placeDownedBody)
        {
            soldierModel.localRotation = lying;
            return;
        }

        Transform parent = soldierModel.parent;
        Quaternion parentRotation = parent != null ? parent.rotation : Quaternion.identity;
        Quaternion worldLying = parentRotation * lying;
        // The player's own feet: the rig's pivot moves to keep the soles down.
        Vector3 feet = transform.position;
        float[] yaws = DownedPoseRules.YawCandidates;

        for (int i = 0; i < yaws.Length; i++)
        {
            Vector3 headDirection = HeadDirection(Quaternion.AngleAxis(yaws[i], Vector3.up) * worldLying);
            placementClearances[i] = headDirection == Vector3.zero ? 0f
                : FallPlacement.Clearance(feet, headDirection, downedBodyLength + 0.1f);
        }

        int pick = Mathf.Max(0, DownedPoseRules.PickDirection(placementClearances, downedBodyLength));
        Quaternion worldBody = Quaternion.AngleAxis(yaws[pick], Vector3.up) * worldLying;
        Vector3 head = HeadDirection(worldBody);

        if (head != Vector3.zero)
        {
            worldBody = SlopeTilt(feet, head, downedBodyLength * 0.85f) * worldBody;
        }

        soldierModel.localRotation = Quaternion.Inverse(parentRotation) * worldBody;
    }

    // Falls with a clip that has room round him, turned on the way down when
    // none has. Each client picks for itself, almost always alike: the same
    // spot, world and seed. False = no clips here.
    private bool StartFall(bool alreadyDown = false)
    {
        fallDriver = soldierModel.GetComponentInChildren<SoldierAnimationDriver>(true);
        fall = -1;

        if (!placeDownedBody || fallDriver == null)
        {
            return false;
        }

        Vector3 at = transform.position;
        int seed = NetworkObject.ObjectId + Mathf.FloorToInt(at.x / 4f) + Mathf.FloorToInt(at.z / 4f);
        int pick = DownedPoseRules.PickFall(seed, FallPlacement.Around(at, Facing()));

        // Down before this client ever saw him: he is lying there already.
        bool instant = alreadyDown || Time.time - seenSince < 1f;

        if (!fallDriver.PlayFall(pick, instant))
        {
            return false;
        }

        fall = pick;
        FitFall(instant);

        if (!instant)
        {
            Quaternion parent = soldierModel.parent != null ? soldierModel.parent.rotation : Quaternion.identity;
            SoldierTracks.NoteFall(setup, pick, parent * fallTo * Quaternion.Inverse(parent * modelStandingLocalRotation));
        }

        return true;
    }

    private Vector3 Facing()
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        return forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
    }

    // Turns the rig to where the body has room and tilts it to the ground
    // between feet and head, smoothly unless instant.
    private void FitFall(bool instant)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("fall fitted");
        downedPlacedAt = transform.position;

        // The player's own feet: the rig's pivot moves to keep the soles down.
        Vector3 feet = transform.position;
        float yaw = DownedPoseRules.FallYaw(fall, FallPlacement.Around(feet, Facing()));
        Vector3 head = Quaternion.AngleAxis(yaw + DownedPoseRules.FallHeadYaw(fall), Vector3.up) * Facing();
        Quaternion parentRotation = soldierModel.parent != null ? soldierModel.parent.rotation : Quaternion.identity;
        Quaternion world = SlopeTilt(feet, head, DownedPoseRules.FallReach(fall) * 0.85f)
            * Quaternion.AngleAxis(yaw, Vector3.up) * parentRotation * modelStandingLocalRotation;

        fallFrom = soldierModel.localRotation;
        fallTo = Quaternion.Inverse(parentRotation) * world;
        fallTurnStarted = Time.time;
        fallTurning = !instant;

        if (instant)
        {
            soldierModel.localRotation = fallTo;
        }
    }

    // ---- Dead: he goes limp (SoldierRagdoll) ----

    private SoldierRagdoll ragdoll;
    private Vector3? deathPush; // null = not heard of yet, or he was dead before this client came
    private bool deathPushHead;
    private ushort deathBody; // his number with BodySync
    private bool diedDown;
    private float wentLimpAt;

    // Comes with his death, either just before it or just after.
    [ObserversRpc]
    private void ObserversDied(Vector3 push, bool head, ushort body)
    {
        deathPush = push;
        deathPushHead = head;
        deathBody = body;

        // Limp already: his death was known a moment before what killed him.
        if (ragdoll != null && Time.time - wentLimpAt < 0.5f)
        {
            Vector3 walking = limpWalking;
            ragdoll.Hit(walking, push, head, NetworkObject.ObjectId);
            SoldierTracks.NoteRagdoll(setup, walking, push, head, NetworkObject.ObjectId);
            BodySync.Track(ragdoll, body);
            return;
        }

        StartRagdoll();
    }

    private Vector3 limpWalking;

    // The one place where a player's body goes limp on this client: the dead
    // always do, also those who were down already. False = not (yet): he is not
    // dead, or hidden (his own player's, until LeaveBody).
    private bool StartRagdoll()
    {
        if (ragdoll != null)
        {
            return true;
        }

        if (State != PlayerLifeState.Dead || soldierModel == null || FrontAmbience.Headless)
        {
            return false;
        }

        SoldierAnimationDriver driver = soldierModel.GetComponentInChildren<SoldierAnimationDriver>(true);

        if (driver == null)
        {
            return false;
        }

        Vector3 walking = diedDown ? Vector3.zero : IsOwner ? ownWalking : driver.Velocity;
        ragdoll = SoldierRagdoll.Go(driver.animator, walking, deathPush ?? Vector3.zero, deathPushHead, NetworkObject.ObjectId);

        if (ragdoll == null)
        {
            return false;
        }

        wentLimpAt = Time.time;
        limpWalking = walking;
        BodySync.Track(ragdoll, deathBody);

        if (deathPush.HasValue)
        {
            SoldierTracks.NoteRagdoll(setup, walking, deathPush.Value, deathPushHead, NetworkObject.ObjectId);
        }

        fall = -1;
        fallTurning = false;
        return true;
    }

    private bool clientSeesDead;

    public override void OnStopClient()
    {
        base.OnStopClient();

        if (clientSeesDead && !FrontAmbience.Headless)
        {
            LeaveBody();
        }
    }

    // The player's own soldier, hidden from him till now: he sees it fall, from
    // its own head (DeathView). A man who was down already lies there.
    private Vector3 ownWalking;

    private void ShowOwnDeath(bool wasDown)
    {
        ownWalking = TryGetComponent(out CharacterController body) && !wasDown ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(body.velocity, Vector3.up), 8f) : Vector3.zero;

        if (FrontAmbience.Headless || setup == null || setup.remoteBody == null)
        {
            return;
        }

        setup.ShowOwnBody(true);
        SoldierAnimationDriver driver = FindSoldierModel() ? soldierModel.GetComponentInChildren<SoldierAnimationDriver>(true) : null;

        if (driver == null)
        {
            setup.ShowOwnBody(false);
            return;
        }

        soldierModel.localPosition = modelStandingLocalPosition;
        soldierModel.localRotation = modelStandingLocalRotation;
        downedBodyLaid = wasDown && StartFall(true);

        if (downedBodyLaid)
        {
            driver.animator.Update(0f);
        }
        else
        {
            driver.SnapToPose();
        }

        DeathView.Begin(setup, driver);
    }

    // The player goes back to the deploy map; his body stays (FallenBodies).
    private void LeaveBody()
    {
        using FrameCosts.Taken cost = FrameCosts.Of("body left lying");
        clientSeesDead = false;

        if (DeathView.Of(setup))
        {
            DeathView.End();
        }

        if (soldierModel == null || soldierModel.parent == null || setup == null || setup.remoteBody == null)
        {
            return;
        }

        // Nobody has seen his own body fall: it was hidden from him. Lay it
        // down now, so he can find it when he comes back.
        if (!setup.remoteBody.activeSelf)
        {
            setup.remoteBody.SetActive(true);

            if (ragdoll == null)
            {
                soldierModel.localPosition = modelStandingLocalPosition;
                soldierModel.localRotation = modelStandingLocalRotation;
            }

            if (!StartRagdoll() && !StartFall(true))
            {
                setup.remoteBody.SetActive(false);
                return;
            }
        }

        setup.DropEnemyContrast();

        // With the anchor over it, which holds its scale.
        FallenBodies.Keep(soldierModel.parent);
        soldierModel = null;
        ragdoll = null;
        fallDriver = null;
        fallTurning = false;
        downedBodyLaid = false;
    }

    private Quaternion SlopeTilt(Vector3 feet, Vector3 head, float run)
    {
        if (!FallPlacement.TryGround(feet, out float feetGround)
            || !FallPlacement.TryGround(feet + head * run, out float headGround))
        {
            return Quaternion.identity;
        }

        // Rotating about (head x up) by +pitch raises the head.
        float pitch = DownedPoseRules.SlopePitchDegrees(headGround - feetGround, run, downedMaxTiltDegrees);
        return Quaternion.AngleAxis(pitch, Vector3.Cross(head, Vector3.up));
    }

    // Flat direction from the feet to the head of a lying rig (its up axis).
    private static Vector3 HeadDirection(Quaternion worldRotation)
    {
        Vector3 direction = worldRotation * Vector3.up;
        direction.y = 0f;

        return direction.sqrMagnitude < 0.01f ? Vector3.zero : direction.normalized;
    }

    // Downed/dead bodies should not physically block living players.
    // A man on the ground is in nobody's way, and nobody shoves him: not with
    // what he walks with (his controller), nor with his body as others see it
    // (his hitboxes, which pushed the downed man's own controller about).
    // Every computer moves nobody but its own player, so only pairs with him count: every
    // body with everybody was a stutter for all with 64 players.
    private const float LyingNear = 15f;

    private void SetBodyCollisionIgnored(bool ignored)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("lying body");
        Collider[] ownColliders = GetComponentsInChildren<Collider>(true);
        nextCollisionCheck = Time.time + 1f;

        if (playerController != null)
        {
            playerController.SetLying(ignored);
        }

        foreach (PlayerNetworkHealth other in FindObjectsByType<PlayerNetworkHealth>())
        {
            if (other == this || (!ignored && other.State != PlayerLifeState.Alive) || (!IsOwner && !other.IsOwner))
            {
                continue;
            }

            // His own is looked at again every second: whoever comes near is in time.
            if (ignored && IsOwner && (other.transform.position - transform.position).sqrMagnitude > LyingNear * LyingNear)
            {
                continue;
            }

            foreach (Collider theirs in other.GetComponentsInChildren<Collider>())
            {
                if (!theirs.enabled || theirs.isTrigger)
                {
                    continue;
                }

                foreach (Collider own in ownColliders)
                {
                    if (own != null && own.enabled && !own.isTrigger && own.gameObject.activeInHierarchy)
                    {
                        Physics.IgnoreCollision(own, theirs, ignored);
                    }
                }
            }
        }
    }

    private float nextCollisionCheck;

    private bool FindSoldierModel()
    {
        if (soldierModel == null && setup != null && setup.remoteBody != null)
        {
            // "SoldierModel" is a non-rotating scale-compensation anchor
            // (see PlayerNetworkSetup.EnsureSoldierModel); the actual rig
            // that rotates for the downed pose is its "SoldierModelRig"
            // child, one level deeper.
            soldierModel = setup.remoteBody.transform.Find("SoldierModel/SoldierModelRig");
        }

        if (soldierModel != null && !modelPoseCached)
        {
            modelStandingLocalPosition = soldierModel.localPosition;
            modelStandingLocalRotation = soldierModel.localRotation;
            modelPoseCached = true;
        }

        return soldierModel != null;
    }

    private void ApplyDownedVisuals(bool downed)
    {
        SetBodyCollisionIgnored(downed);

        if (setup != null && setup.remoteBody != null)
        {
            Transform body = setup.remoteBody.transform;

            if (FindSoldierModel())
            {
                // Soldier model: pivot is at the feet, so rotating it in
                // place lays the body down at ground level instead of
                // swinging it around the capsule's offset center.
                if (ragdoll != null)
                {
                    return;
                }

                soldierModel.localPosition = modelStandingLocalPosition;

                if (!downed)
                {
                    downedBodyLaid = false;
                    fallTurning = false;
                    fall = -1;
                    soldierModel.localRotation = modelStandingLocalRotation;

                    if (fallDriver != null)
                    {
                        fallDriver.StandUp();
                    }
                }
                else if (!downedBodyLaid)
                {
                    // Once: a downed man who dies stays lying as he is.
                    downedBodyLaid = true;

                    if (!StartRagdoll() && !StartFall())
                    {
                        LayDownedBody();
                    }
                }
            }
            else
            {
                body.localPosition = downed ? downedBodyLocalPosition : standingBodyLocalPosition;
                body.localRotation = downed
                    ? standingBodyLocalRotation * Quaternion.Euler(downedBodyLocalEulerAngles)
                    : standingBodyLocalRotation;
            }
        }

        if (!IsOwner)
        {
            return;
        }

        if (playerController != null)
        {
            playerController.enabled = !downed;
        }

        if (rifle != null)
        {
            // A disabled rifle stops running its aim update, so ADS zoom and
            // a latched toggle-ADS would otherwise survive the whole downed
            // state and carry into the revive.
            if (downed)
            {
                rifle.BreakOffReload();
                rifle.ForceStopAiming();
            }

            rifle.enabled = !downed;
        }

        if (setup != null && setup.cameraRoot != null)
        {
            Vector3 cameraPosition = standingCameraLocalPosition;

            // His own eyes first, or the periscope's height is taken off what is set here.
            if (playerController != null)
            {
                playerController.CameraLift = 0f;
            }

            if (downed)
            {
                cameraPosition.y = downedCameraHeight;
            }

            setup.cameraRoot.transform.localPosition = cameraPosition;
        }
    }
}
