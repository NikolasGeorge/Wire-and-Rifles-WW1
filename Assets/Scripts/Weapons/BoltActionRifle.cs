using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class BoltActionRifle : NetworkBehaviour
{
    public Camera playerCamera;
    public PlayerController playerController;
    public WeaponData weaponData;
    public WeaponRecoil weaponRecoil;
    public Transform muzzlePoint;
    public GameObject muzzleFlashPrefab;
    public GameObject bulletImpactPrefab;
    public float bulletImpactLifetime = 2f;
    public AudioSource audioSource;
    public HitMarkerUI hitMarkerUI;

    [Header("Friendly Fire")]
    public PlayerTeam shooterTeam;
    public bool allowFriendlyFire;
    public bool showFriendlyFireDebugLogs = true;

    [Header("Weapon Sprint Pose")]
    public Transform weaponHolder;
    public bool forceSprintPoseForTesting;
    public bool captureNormalPoseOnStart = true;
    public Vector3 normalWeaponLocalPosition;
    public Vector3 sprintWeaponLocalPosition = new Vector3(0.15f, -0.45f, 0.15f);
    public Vector3 normalWeaponLocalRotation;
    public Vector3 sprintWeaponLocalRotation = new Vector3(25f, -10f, 8f);
    public float weaponPoseMoveSpeed = 10f;

    [Tooltip("Scales how hard this weapon's near-misses suppress, on top of damage weighting.")]
    public float suppressionMultiplier = 1f;

    [Header("Aiming Down Sights")]
    public bool isAiming;
    // Latch for toggle-ADS gameplay option (see GameSettings.ToggleAds).
    private bool adsToggleState;
    public bool canAimDuringSprintLockout;
    // Held low by a handle (WeaponVisuals.HandGrips.fromAbove): aiming only steadies it, by the crosshair.
    [HideInInspector] public bool fromTheHip;
    public Vector3 aimWeaponLocalPosition = new Vector3(0f, -0.08f, 0.25f);
    public Vector3 aimWeaponLocalRotation = Vector3.zero;
    public float hipFieldOfView = 70f;
    public float aimFieldOfView = 45f;

    // How far the gun is up at his eye: the gun, the zoom and all its sway go by the one number, so that
    // they arrive together. AimTime is the same without the easing.
    public float AimBlend { get; private set; }
    public float AimTime { get; private set; }
    private float lowTime;          // down for running, the same way
    private float throughScopeAt = -1f;
    private float clickedAt = -1f;  // a click that has not been fired yet (FeelRules.ClickKept)

    private bool HasScope => aimFieldOfView < 10f;

    private bool handlingDefaultsCaptured;
    private float defaultWeaponPoseMoveSpeed;
    private float defaultRecoilPositionRecovery = 14f;
    private float defaultRecoilRotationRecovery = 16f;

    [Range(0f, 1f)]
    public float aimAccuracy01;

    [Header("Class Weapon")]
    public WeaponFireMode fireMode = WeaponFireMode.BoltAction;
    public float damageMid = -1f;
    public float damageLong = -1f;
    public float closeRangeEnd = 50f;
    public float midRangeEnd = 100f;
    public int pelletsPerShot = 1;
    public float pelletSpreadAngle = 10f;
    public bool shellByShellReload;
    public bool requiresDeploySetup;
    public float deploySetupTime = 1.5f;

    [Header("Headshot")]
    public float headshotDamageMultiplier = 2f;

    private int currentAmmo;
    private int reserveAmmo;
    private bool isCyclingBolt;
    private float nextAutomaticShotAt;
    private bool isReloading;
    private Coroutine reloadRoutine;
    private Coroutine reloadSounds; // his own or, on other screens, the ones heard of him
    private int reloadedSoFar;      // shells this reload has put in already
    private int rapidFireChainShotIndex;
    private float lastShotTime = -999f;
    private float rapidFireCurrentPenaltyPercent;

    // Battlefield 1's numbers for this gun (Bf1Guns); null = ours alone.
    private Bf1Gun like;
    private bool ShootsLikeIt => like != null && like.Rpm > 0f; // spread and recoil too
    private float spreadGrown;

    // Server-authoritative mirror of ammo and fire timing, used to validate
    // client shot reports. Client-side fields above stay for responsiveness.
    private int serverCurrentAmmo;
    private int serverReserveAmmo;
    private bool serverIsReloading;
    private Coroutine serverReloadRoutine;
    private int serverReloadedSoFar;

    // Virtual fire schedule: the earliest time the next shot is due. RPCs
    // only arrive on network ticks, so shots land early or late by up to a
    // tick; a schedule absorbs that jitter while still capping the long-run
    // rate at one shot per fire interval.
    private float serverNextShotDueTime = float.NegativeInfinity;

    private const float ServerFireJitterAllowance = 0.03f;
    private const float ServerShotOriginTolerance = 4f;
    private const float ServerRangeTolerance = 1.1f;
    private const float ApproximateEyeHeight = 1.6f;

    // How far a reported impact may sit from the target's server-side body.
    // There is no lag compensation (Fish-Net Pro), so this has to cover the
    // distance a target moves during latency plus interpolation.
    private const float ServerHitTargetTolerance = 2.5f;

    [Header("Server Hit Check")]
    [Tooltip("How close a reported impact must be to where the target was during the shooter's latency (the server's " +
        "position history). Hits farther than this but within 2.5 m of the target now are still accepted and logged, " +
        "unless Strict Hit History is on.")]
    public float serverHitHistoryTolerance = 1.5f;

    [Tooltip("Turn away hits that only pass the loose 2.5 m rule. Leave off until playtest logs show no " +
        "\"Hit accepted on the 2.5 m rule only\" lines from honest players.")]
    public bool strictHitHistory;

    // The largest per-pellet multiplier a non-head hitbox can carry.
    private const float ServerMaxBodyMultiplier = 1f;

    public int CurrentAmmo => currentAmmo;
    public int ReserveAmmo => reserveAmmo;

    // Class loadouts override the WeaponData default reserve at spawn. Stored
    // so Start() cannot stomp it regardless of callback ordering. The start
    // value is what a fresh spawn carries; the cap is what crates can top up to.
    private int classReserveAmmoStart = -1;
    private int classReserveAmmoOverride = -1;

    private PlayerNetworkHealth lifeHealth;
    private PlayerSuppression suppression;

    private bool ShooterIsAlive => lifeHealth == null || lifeHealth.State == PlayerLifeState.Alive;

    private float deployTimer;
    private bool braces; // aims a machine gun with his gas mask on: no sights, but he sets it up

    public bool IsDeployed => !requiresDeploySetup || deployTimer >= deploySetupTime;

    // Deploy is an incentive, not a gate: the weapon always fires, but a
    // completed deploy shrinks spread and recoil to these fractions. The first only with our own
    // numbers: with Battlefield 1's its bipod does it (Bf1Gun.Spread).
    public float deployedSpreadMultiplier = 0.3f;
    public float deployedRecoilMultiplier = 0.25f;

    private bool DeployBonusActive => requiresDeploySetup && deployTimer >= deploySetupTime;

    // Which gun this is, for its own shot (WeaponSounds).
    public WeaponId Weapon { get; set; }

    // Replaces the shared WeaponData with a per-instance copy carrying this
    // class's primary stats. Runs on every instance (server and clients) from
    // PlayerNetworkSetup.ApplyClass, so all sides agree on damage, fire rate,
    // and clip size, and the server's fire-rate validation uses the right
    // interval.
    public void ApplyWeaponProfile(WeaponProfile profile)
    {
        if (weaponData == null)
        {
            return;
        }

        // The prefab's handling, for weapons that leave it unset.
        if (!handlingDefaultsCaptured)
        {
            handlingDefaultsCaptured = true;
            defaultWeaponPoseMoveSpeed = weaponPoseMoveSpeed;

            if (weaponRecoil != null)
            {
                defaultRecoilPositionRecovery = weaponRecoil.positionRecoverySpeed;
                defaultRecoilRotationRecovery = weaponRecoil.rotationRecoverySpeed;
            }
        }

        weaponPoseMoveSpeed = profile.weaponPoseMoveSpeed > 0f ? profile.weaponPoseMoveSpeed : defaultWeaponPoseMoveSpeed;

        weaponData = Instantiate(weaponData);
        weaponData.weaponName = profile.displayName;
        weaponData.damage = profile.damageClose;
        weaponData.range = profile.range;
        weaponData.muzzleVelocity = profile.muzzleVelocity;
        weaponData.clipSize = profile.clipSize;
        weaponData.startingReserveAmmo = profile.reserveAmmo;
        weaponData.boltCycleTime = profile.fireInterval;
        weaponData.reloadTime = profile.reloadTime;
        weaponData.baseInaccuracyAngle = profile.baseInaccuracyAngle;
        weaponData.movingInaccuracyPenalty = profile.movingInaccuracyPenalty;
        weaponData.hipInaccuracyPenalty = profile.hipInaccuracyPenalty;
        weaponData.airborneInaccuracyPenalty = profile.airborneInaccuracyPenalty;
        weaponData.aimingInaccuracyMultiplier = profile.aimingInaccuracyMultiplier;
        weaponData.aimAccuracyBuildTime = profile.aimAccuracyBuildTime;
        weaponData.aimMoveSpeedMultiplier = profile.aimMoveSpeedMultiplier;
        weaponData.useRapidFireAccuracyPenalty = profile.useRapidFirePenalty;

        like = profile.battlefield;
        spreadGrown = 0f;
        if (weaponRecoil != null) weaponRecoil.Like(ShootsLikeIt ? like : null, profile.fireInterval);

        fireMode = profile.fireMode;
        damageMid = profile.damageMid;
        damageLong = profile.damageLong;
        closeRangeEnd = profile.closeRangeEnd;
        midRangeEnd = profile.midRangeEnd;
        pelletsPerShot = Mathf.Max(1, profile.pelletsPerShot);
        pelletSpreadAngle = profile.pelletSpreadAngle;
        shellByShellReload = profile.shellByShellReload;
        requiresDeploySetup = profile.requiresDeploySetup;
        deploySetupTime = profile.deploySetupTime;

        // Unset in a profile means "ordinary", not "cannot suppress".
        suppressionMultiplier = profile.suppressionMultiplier > 0f ? profile.suppressionMultiplier : 1f;

        hipFieldOfView = profile.hipFieldOfView;
        aimFieldOfView = profile.aimFieldOfView;

        if (weaponRecoil != null)
        {
            weaponRecoil.hipRecoilMultiplier = profile.hipRecoilMultiplier;
            weaponRecoil.aimRecoilMultiplier = profile.aimRecoilMultiplier;
            weaponRecoil.cameraPitchKick = profile.cameraPitchKick;
            weaponRecoil.cameraYawRandom = profile.cameraYawRandom;
            weaponRecoil.positionRecoverySpeed = profile.recoilPositionRecovery > 0f
                ? profile.recoilPositionRecovery : defaultRecoilPositionRecovery;
            weaponRecoil.rotationRecoverySpeed = profile.recoilRotationRecovery > 0f
                ? profile.recoilRotationRecovery : defaultRecoilRotationRecovery;
        }

        currentAmmo = weaponData.clipSize;
        SetClassReserveAmmo(profile.reserveAmmo);

        if (IsServerInitialized)
        {
            // Another gun in the middle of loading (an elite's kit): what was being loaded was the old one.
            if (serverReloadRoutine != null)
            {
                StopCoroutine(serverReloadRoutine);
            }

            serverIsReloading = false;
            serverReloadedSoFar = 0;
            serverCurrentAmmo = weaponData.clipSize;
        }
    }

    // The server's own count, and the most the reserve can hold (ammo crates
    // and the ammo pouch fill up to it).
    public int ServerReserveAmmo => serverReserveAmmo;
    public int ReserveCap => weaponData == null ? 0
        : classReserveAmmoOverride >= 0 ? classReserveAmmoOverride : weaponData.startingReserveAmmo;
    public int ClipSize => weaponData != null ? weaponData.clipSize : 0;

    // Server-side resupply from ammo crates: tops up the authoritative
    // reserve (capped at the weapon's full loadout) and mirrors the new count
    // back to the owning client.
    public void ServerGrantReserveAmmo(int amount)
    {
        if (!IsServerInitialized || weaponData == null)
        {
            return;
        }

        int cap = ReserveCap;

        if (serverReserveAmmo >= cap)
        {
            return;
        }

        int granted = Mathf.Min(cap, serverReserveAmmo + amount) - serverReserveAmmo;
        serverReserveAmmo += granted;

        if (Owner != null && Owner.IsActive)
        {
            TargetReserveAmmoUpdated(Owner, serverReserveAmmo, granted, serverIsReloading);
        }
    }

    [TargetRpc]
    private void TargetReserveAmmoUpdated(NetworkConnection connection, int newReserve, int granted, bool serverReloading)
    {
        // Around a reload the two counts differ for a moment: one of them has
        // the clip taken off already, the other not yet.
        if (serverReloading || isReloading)
        {
            newReserve = reserveAmmo + granted;
        }

        // Resupply is otherwise completely silent — the number in the corner
        // just quietly climbs and nobody notices the crate is working.
        if (newReserve > reserveAmmo)
        {
            ProceduralAudio.PlayAt(ProceduralAudio.Resupply, transform.position, 0.35f);
        }

        reserveAmmo = newReserve;
    }

    // Players spawn with the profile's full reserve, but the CAP is 150% of
    // it — Support's ammo crate can overfill everyone half again beyond a
    // fresh spawn.
    public void SetClassReserveAmmo(int reserve)
    {
        classReserveAmmoStart = reserve;
        classReserveAmmoOverride = reserve * 3 / 2;
        reserveAmmo = reserve;

        if (IsServerInitialized)
        {
            serverReserveAmmo = reserve;
        }
    }
    public bool IsReloading => isReloading;
    public bool IsEmpty => currentAmmo <= 0;
    public float RapidFireCurrentPenaltyPercent => rapidFireCurrentPenaltyPercent;

    public bool IsSprintFireLocked
    {
        get
        {
            if (playerController == null || weaponData == null)
            {
                return false;
            }

            if (playerController.IsSprinting)
            {
                return true;
            }

            float timeSinceSprintEnded = Time.time - playerController.LastSprintEndTime;

            return timeSinceSprintEnded < weaponData.sprintFireLockoutTime;
        }
    }

    public float SprintFireLockoutRemaining
    {
        get
        {
            if (playerController == null || weaponData == null)
            {
                return 0f;
            }

            if (playerController.IsSprinting)
            {
                return weaponData.sprintFireLockoutTime;
            }

            float timeSinceSprintEnded = Time.time - playerController.LastSprintEndTime;
            float remainingTime = weaponData.sprintFireLockoutTime - timeSinceSprintEnded;

            return Mathf.Max(0f, remainingTime);
        }
    }

    public float CurrentInaccuracyAngle
    {
        get
        {
            if (weaponData == null)
            {
                return 0f;
            }

            float inaccuracy = weaponData.baseInaccuracyAngle, moving = 0f;

            if (playerController != null)
            {
                moving = AccuracyRules.MovingShare(playerController.IsMoving, playerController.IsCrouching);
                inaccuracy += weaponData.movingInaccuracyPenalty * moving;

                if (!playerController.IsGrounded)
                {
                    inaccuracy += weaponData.airborneInaccuracyPenalty;
                }
            }

            float aimMultiplier = Mathf.Lerp(1f, weaponData.aimingInaccuracyMultiplier, aimAccuracy01);
            inaccuracy = inaccuracy * aimMultiplier + weaponData.hipInaccuracyPenalty * (1f - aimAccuracy01);

            // Held low by its handle it is fired from the hip, aimed or not.
            if (ShootsLikeIt)
            {
                inaccuracy = like.Spread(fromTheHip ? 0f : aimAccuracy01, moving, spreadGrown, DeployBonusActive && !fromTheHip, Pinned)
                    + (playerController != null && !playerController.IsGrounded ? weaponData.airborneInaccuracyPenalty : 0f);
            }

            if (weaponData.useRapidFireAccuracyPenalty && rapidFireCurrentPenaltyPercent > 0f)
            {
                inaccuracy *= 1f + rapidFireCurrentPenaltyPercent;
            }

            // Held low by its handle, steadying it tames the kick and nothing else (the user: it was pinpoint).
            if (DeployBonusActive && !fromTheHip && !ShootsLikeIt)
            {
                inaccuracy *= deployedSpreadMultiplier;
            }

            // Being shot at: Battlefield 1's guns have it in their own spread.
            return ShootsLikeIt ? inaccuracy : inaccuracy + Pinned.MinSpread;
        }
    }

    // What being shot at does to this gun now (SuppressionRules).
    private SuppressionRules.Penalty Pinned
    {
        get
        {
            if (suppression == null)
            {
                suppression = GetComponentInParent<PlayerSuppression>(); // put on as he comes in, maybe after this gun woke up
            }

            return suppression != null ? SuppressionRules.On(Weapon, suppression.PenaltyShare) : default;
        }
    }

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>();
        }

        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }

        if (weaponRecoil == null)
        {
            weaponRecoil = GetComponent<WeaponRecoil>();
        }

        if (shooterTeam == null)
        {
            shooterTeam = GetComponentInParent<PlayerTeam>();
        }

        lifeHealth = GetComponent<PlayerNetworkHealth>();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (weaponData == null)
        {
            Debug.LogError("No WeaponData assigned to BoltActionRifle.");
            return;
        }

        if (playerCamera != null)
        {
            playerCamera.fieldOfView = HipFieldOfView;
        }

        if (weaponHolder != null && captureNormalPoseOnStart)
        {
            normalWeaponLocalPosition = weaponHolder.localPosition;
            normalWeaponLocalRotation = weaponHolder.localEulerAngles;
        }

        currentAmmo = weaponData.clipSize;
        reserveAmmo = classReserveAmmoStart >= 0 ? classReserveAmmoStart : weaponData.startingReserveAmmo;

        Debug.Log(weaponData.weaponName + " loaded. Ammo: " + currentAmmo + "/" + reserveAmmo);
    }

    private void OnDisable()
    {
        flameHeld = 0f;
        AimBlend = AimTime = lowTime = 0f;
        clickedAt = -1f;
        LetKickCome();

        if (playerCamera != null)
        {
            playerCamera.fieldOfView = HipFieldOfView;
        }

        if (playerController != null)
        {
            playerController.SetWeaponMoveSpeedMultiplier(1f);
        }
    }

    // Called when the item-slot system switches away from the rifle, so ADS
    // zoom and the aim move-speed penalty never stay stuck.
    public void ForceStopAiming()
    {
        isAiming = false;
        flameHeld = 0f;
        adsToggleState = false;

        if (playerController != null)
        {
            playerController.SetWeaponMoveSpeedMultiplier(1f);
        }
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        if (weaponData != null)
        {
            serverCurrentAmmo = weaponData.clipSize;
            serverReserveAmmo = classReserveAmmoStart >= 0 ? classReserveAmmoStart : weaponData.startingReserveAmmo;
        }
    }

    private void Update()
    {
        if (!IsOwner || !ShooterIsAlive)
        {
            flameHeld = 0f;
            LetKickCome();
            if (!IsOwner && Burns) ShowOthersCharge();
            return;
        }

        UpdateRapidFirePenaltyReset();

        if (ShootsLikeIt && spreadGrown != 0f && Time.time - lastShotTime > weaponData.boltCycleTime + 0.02f)
        {
            spreadGrown = Mathf.MoveTowards(spreadGrown, 0f, like.Close * (1f + Pinned.Close) * Time.deltaTime);
        }

        UpdateAiming();
        HandleAimPoseTuning();

        // Nobody loads while he runs: not begun, and not gone on with either.
        if (isReloading && playerController != null && playerController.IsSprinting)
        {
            BreakOffReload();
        }

        // LMG setup: deploying means holding aim in place for the setup time.
        if (requiresDeploySetup)
        {
            bool movingBreaksDeploy = playerController != null && playerController.IsMoving;
            deployTimer = (isAiming || braces) && !movingBreaksDeploy ? deployTimer + Time.deltaTime : 0f;
        }

        if (Mouse.current == null || Keyboard.current == null || weaponData == null)
        {
            return;
        }

        if (PauseMenu.IsOpen || FortificationBuilder.MenuOpen || ChatBox.BlocksInput || SpawnSwoop.IsPlaying || GasMask.HandsBusy)
        {
            flameHeld = 0f;
            LetKickCome();
            return;
        }

        UpdateBothBarrels();

        if (Burns)
        {
            UpdateFlameCharge();
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            clickedAt = Time.time;
        }

        bool firePressed = fireMode == WeaponFireMode.Automatic
            ? Mouse.current.leftButton.isPressed
            : clickedAt >= 0f && Time.time - clickedAt <= FeelRules.ClickKept;

        // Only the bolt and coming out of a run are waited for; anything else has had its answer.
        if (firePressed && !TryFire() && !isCyclingBolt && !IsSprintFireLocked)
        {
            clickedAt = -1f;
        }

        if (GameSettings.Pressed(GameAction.Reload) || ShouldReloadByItself)
        {
            TryReload();
        }
    }

    // After WeaponRecoil, so that the gun kicks in the very frame it is fired in; FirstPersonView's own
    // LateUpdate, which puts the hands on it, comes later.
    private void LateUpdate()
    {
        if (IsOwner && ShooterIsAlive)
        {
            UpdateWeaponSprintPose();
        }
    }

    // Empty: he loads again without being told (the user's wish), as soon as the last shot is
    // over and he may.
    private float emptiedAt;
    private const float ReloadsAfter = 0.35f;

    private bool ShouldReloadByItself => currentAmmo <= 0 && reserveAmmo > 0 && !isReloading && !isCyclingBolt
        && Time.time >= Mathf.Max(emptiedAt + ReloadsAfter, nextAutomaticShotAt) && !IsSprintFireLocked
        && (!TryGetComponent(out PlayerItemSlots slots) || slots.RifleActive);

    private void UpdateRapidFirePenaltyReset()
    {
        if (weaponData == null || !weaponData.useRapidFireAccuracyPenalty)
        {
            rapidFireChainShotIndex = 0;
            rapidFireCurrentPenaltyPercent = 0f;
            return;
        }

        if (Time.time - lastShotTime > weaponData.rapidFireResetTime)
        {
            rapidFireChainShotIndex = 0;
            rapidFireCurrentPenaltyPercent = 0f;
        }
    }

    private void UpdateAiming()
    {
        if (Mouse.current == null)
        {
            isAiming = false;
            aimAccuracy01 = 0f;
            RaiseGun(false);
            ApplyAimMoveSpeedPenalty(false);
            return;
        }

        bool aimInputActive;

        if (GameSettings.ToggleAds && !Burns)
        {
            // Right-click flips ADS on/off and holds it.
            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                adsToggleState = !adsToggleState;
            }

            aimInputActive = adsToggleState;
        }
        else
        {
            adsToggleState = false;
            aimInputActive = Mouse.current.rightButton.isPressed;
        }

        bool blockedBySprint = IsSprintFireLocked && !canAimDuringSprintLockout;

        bool wantsTo = aimInputActive && !blockedBySprint && !isReloading && !GasMask.HandsBusy
            && !PauseMenu.IsOpen && !FortificationBuilder.MenuOpen;
        braces = wantsTo && requiresDeploySetup && GasMask.On;
        isAiming = wantsTo && !braces && !GasMask.BlocksSights();

        // Keep the toggle latch in sync when aiming is force-broken, so the
        // next right-click always turns ADS on rather than off.
        if (!isAiming && !braces)
        {
            adsToggleState = false;
        }

        bool groundedForAimBonus = playerController == null || playerController.IsGrounded;
        bool shouldApplyAimAccuracy = isAiming && groundedForAimBonus;

        float targetAimAccuracy = shouldApplyAimAccuracy ? 1f : 0f;
        float buildTime = weaponData != null ? weaponData.aimAccuracyBuildTime : 0.2f;

        if (buildTime <= 0f)
        {
            aimAccuracy01 = targetAimAccuracy;
        }
        else
        {
            aimAccuracy01 = Mathf.MoveTowards(aimAccuracy01, targetAimAccuracy, Time.deltaTime / buildTime);
        }

        RaiseGun(isAiming);
        ApplyAimMoveSpeedPenalty(isAiming);
    }

    private void RaiseGun(bool aiming)
    {
        float seconds = FeelRules.AimSeconds(weaponData != null ? weaponData.aimAccuracyBuildTime : 0.2f, HasScope);
        AimTime = Mathf.MoveTowards(AimTime, aiming ? 1f : 0f, Time.deltaTime / seconds);
        AimBlend = FeelRules.Raise(AimTime);

        if (weaponRecoil != null)
        {
            weaponRecoil.Aimed = AimBlend;
        }

        UpdateCameraFov(aiming);
    }

    private void ApplyAimMoveSpeedPenalty(bool aiming)
    {
        if (playerController == null)
        {
            return;
        }

        if (weaponData == null)
        {
            playerController.SetWeaponMoveSpeedMultiplier(1f);
            return;
        }

        playerController.SetWeaponMoveSpeedMultiplier(aiming ? weaponData.aimMoveSpeedMultiplier : 1f);
    }

    // The weapon's hip FOV moved by the player's Field of View setting
    // (Options > Graphics). Aiming zoom stays the weapon's own, so a scope
    // magnifies the same for everyone.
    public float HipFieldOfView =>
        Mathf.Clamp(hipFieldOfView + GameSettings.FieldOfView - GameSettings.DefaultFieldOfView, 50f, 110f);

    private void UpdateCameraFov(bool aiming)
    {
        if (playerCamera == null)
        {
            return;
        }

        bool through = HasScope && aiming && AimTime >= 1f;

        if (!through)
        {
            throughScopeAt = -1f;
            playerCamera.fieldOfView = Mathf.Lerp(HipFieldOfView, HasScope ? HipFieldOfView * FeelRules.ScopeLeansIn : aimFieldOfView, AimBlend);
        }
        else
        {
            if (throughScopeAt < 0f) throughScopeAt = Time.time;
            playerCamera.fieldOfView = FeelRules.ScopeView(aimFieldOfView, Time.time - throughScopeAt);
        }

        if (playerController != null)
        {
            playerController.SetLookReferenceFieldOfView(HipFieldOfView);
        }
    }

    private void UpdateWeaponSprintPose()
    {
        if (weaponHolder == null)
        {
            Debug.LogWarning("Weapon holder is not assigned.");
            return;
        }

        // Up again while he may not fire yet after a run: it is there the moment he may.
        bool runs = forceSprintPoseForTesting || (playerController != null && playerController.IsSprinting);
        float seconds = runs || weaponData == null ? 2.5f / Mathf.Max(0.1f, weaponPoseMoveSpeed) : Mathf.Max(0.05f, weaponData.sprintFireLockoutTime);
        lowTime = Mathf.MoveTowards(lowTime, runs ? 1f : 0f, Time.deltaTime / seconds);

        float low = FeelRules.Raise(lowTime);
        Vector3 position = Vector3.Lerp(Vector3.Lerp(normalWeaponLocalPosition, sprintWeaponLocalPosition, low), aimWeaponLocalPosition, AimBlend);
        Quaternion rotation = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(normalWeaponLocalRotation), Quaternion.Euler(sprintWeaponLocalRotation), low),
            Quaternion.Euler(aimWeaponLocalRotation), AimBlend);

        if (weaponRecoil != null)
        {
            position += weaponRecoil.PositionOffset;
            rotation *= Quaternion.Euler(weaponRecoil.RotationOffset);
        }

        weaponHolder.localPosition = position;
        weaponHolder.localRotation = rotation;
    }

    // ---- Both barrels (the user: held down, "to negate the recoil but dump ammo") ----

    private float otherBarrelAt = -1f; // when it goes off if he still holds the button; under 0 = it does not

    private void UpdateBothBarrels()
    {
        if (otherBarrelAt < 0f)
        {
            return;
        }

        if (!Mouse.current.leftButton.isPressed || !WeaponProfiles.HasTwoBarrels(Weapon) || currentAmmo <= 0 || isReloading)
        {
            LetKickCome();
        }
        else if (Time.time >= otherBarrelAt)
        {
            if (weaponRecoil != null) weaponRecoil.ForgetKick();
            LetKickCome();
            TryFire(true);
        }
    }

    private void LetKickCome()
    {
        otherBarrelAt = -1f;
        if (weaponRecoil != null) weaponRecoil.HeldBack = false;
    }

    // Has he fired? other: the second barrel, on the heels of the first.
    private bool TryFire(bool other = false)
    {
        if (isReloading)
        {
            return false;
        }

        if ((isCyclingBolt && !other) || (fireMode == WeaponFireMode.Automatic && Time.time < nextAutomaticShotAt))
        {
            return false;
        }

        if (!CanFireAfterSprint())
        {
            return false;
        }

        if (currentAmmo <= 0)
        {
            TryReload();
            return false;
        }

        clickedAt = -1f;
        Fire();
        currentAmmo--;
        emptiedAt = Time.time;

        if (!other && currentAmmo > 0 && weaponRecoil != null && WeaponProfiles.HasTwoBarrels(Weapon) && Mouse.current.leftButton.isPressed)
        {
            otherBarrelAt = Time.time + FeelRules.BothBarrelsAfter;
            weaponRecoil.HeldBack = true;
        }

        Debug.Log("Ammo: " + currentAmmo + "/" + reserveAmmo);

        if (fireMode == WeaponFireMode.Automatic)
        {
            nextAutomaticShotAt = WeaponProfiles.NextShotAt(nextAutomaticShotAt, Time.time, Time.deltaTime, weaponData.boltCycleTime);
        }
        else
        {
            StartCoroutine(CycleBolt());
        }

        FirstPersonView firstPerson = GetComponent<FirstPersonView>();

        if (firstPerson != null && fireMode == WeaponFireMode.BoltAction)
        {
            firstPerson.PlayBolt(weaponData.boltCycleTime);
        }
        else if (firstPerson != null)
        {
            firstPerson.PlayPump(weaponData.boltCycleTime);
        }

        if (WeaponProfiles.IsShotgun(Weapon))
        {
            StartCoroutine(PumpSound());
        }

        return true;
    }

    private bool CanFireAfterSprint()
    {
        return !IsSprintFireLocked;
    }

    private void Fire()
    {
        bool burstBegins = Time.time - lastShotTime > weaponData.boltCycleTime * 1.5f + 0.05f;
        UpdateRapidFirePenaltyForShot();

        // Capture the aim ray from the camera's orientation at the moment of
        // the trigger pull, before recoil kicks the camera for the NEXT shot.
        Ray ray = GetShotRay();

        if (ShootsLikeIt)
        {
            float moving = playerController == null ? 0f : AccuracyRules.MovingShare(playerController.IsMoving, playerController.IsCrouching);
            spreadGrown = DeployBonusActive && !fromTheHip ? 0f : like.Grow(fromTheHip ? 0f : aimAccuracy01, moving, spreadGrown, burstBegins, Pinned);
        }

        if (!Burns)
        {
            PlayFireSound();
            SpawnMuzzleFlash();
            StartCoroutine(EjectBrass());
        }

        NoteShot();

        if (TryGetComponent(out FirstPersonView view))
        {
            view.PlayShot();
        }

        if (weaponRecoil != null)
        {
            float recoilMultiplier = weaponRecoil.GetRecoilMultiplier(isAiming);

            float steadied = DeployBonusActive ? deployedRecoilMultiplier : 1f;
            weaponRecoil.Pinned = Pinned;
            weaponRecoil.ApplyRecoil(recoilMultiplier * steadied, steadied);
        }

        if (pelletsPerShot > 1)
        {
            FirePellets(ray);
            return;
        }

        FireOne(ray, weaponData.range, false);
    }

    // charged: the flamethrower's (BoltActionRifle.Flame.cs).
    private void FireOne(Ray ray, float range, bool charged)
    {
        bool didHit = SoldierHitboxes.Raycast(ray, out RaycastHit hit, range, out BodyPart part);

        // Through cover, the anti-tank rifle's: on from the other side of it, for as much as it
        // can. What it goes through is hit too, the first piece of it that somebody has built.
        FortificationStructure pierced = null;
        Vector3 piercedAt = Vector3.zero;
        float left = PierceRules.DepthOf(Weapon);

        for (int piece = 0; piece < PierceRules.Pieces && didHit && Piercing.Through(hit, ray.direction, ref left, out RaycastHit exit); piece++)
        {
            if (pierced == null && (pierced = hit.collider.GetComponentInParent<FortificationStructure>()) != null) piercedAt = hit.point;
            float gone = Vector3.Dot(exit.point - ray.origin, ray.direction) + 0.02f;
            didHit = gone < range && SoldierHitboxes.Raycast(new Ray(ray.origin + ray.direction * gone, ray.direction), out hit, range - gone, out part);
        }

        Vector3 shotStartPoint = muzzlePoint != null ? muzzlePoint.position : ray.origin;
        Vector3 shotEndPoint = didHit ? hit.point : ray.origin + ray.direction * range;
        Vector3 hitNormal = didHit ? hit.normal : Vector3.zero;

        NetworkObject targetObject = null;
        float bodyMultiplier = 0f;
        byte headHits = 0;
        int structureId = -1;
        int garrisonPost = -1;

        if (didHit)
        {
            targetObject = hit.collider.GetComponentInParent<NetworkObject>();

            if (targetObject == NetworkObject)
            {
                targetObject = null;
            }

            GarrisonBody garrisonBody = targetObject == null ? hit.collider.GetComponentInParent<GarrisonBody>() : null;

            if (targetObject != null || (garrisonBody != null && garrisonBody.PostIndex >= 0))
            {
                GetHitboxInfo(hit.collider, part, out float damageMultiplier, out bool isHeadshot);

                if (isHeadshot)
                {
                    headHits = 1;
                }
                else
                {
                    bodyMultiplier = damageMultiplier;
                }

                if (targetObject == null)
                {
                    garrisonPost = garrisonBody.PostIndex;
                }
            }
            else
            {
                FortificationStructure fortification = hit.collider.GetComponentInParent<FortificationStructure>();

                if (fortification != null)
                {
                    structureId = fortification.id;
                }
            }
        }

        if (pierced != null) structureId = pierced.id;
        ShowHoles(ray.origin, shotEndPoint);

        ServerReportFire(ray.origin, shotStartPoint, shotEndPoint, didHit, hitNormal, targetObject,
            garrisonPost >= 0 ? 0f : bodyMultiplier, garrisonPost >= 0 ? (byte)0 : headHits,
            structureId, (byte)(structureId >= 0 ? 1 : 0), pierced != null ? piercedAt : shotEndPoint, charged);

        if (garrisonPost >= 0)
        {
            ServerReportGarrisonHit(ray.origin, shotEndPoint, garrisonPost, bodyMultiplier, headHits);
        }

        StartCoroutine(ResolveShotAfterTravel(ray, didHit, hit, shotStartPoint, shotEndPoint, targetObject, charged));
    }

    // Shotgun: every pellet gets its own spread ray and resolves its own
    // impact/dummy damage locally, but pellets that hit the same networked
    // target are combined into ONE server report whose damage multiplier is
    // the sum of the per-pellet hitbox multipliers (weaponData.damage is
    // per-pellet). Only the first networked target hit is reported — one
    // trigger pull, one server-validated hit.
    private void FirePellets(Ray aimRay)
    {
        Vector3 shotStartPoint = muzzlePoint != null ? muzzlePoint.position : playerCamera.transform.position;

        NetworkObject reportTarget = null;
        float reportBodyMultiplier = 0f;
        int reportHeadHits = 0;
        Vector3 reportEndPoint = Vector3.zero;
        Vector3 reportNormal = Vector3.zero;

        // Pellets that hit a structure are counted and reported with the
        // shot, so the server computes the structure damage itself.
        int reportStructureId = -1;
        int reportStructurePellets = 0;
        Vector3 reportStructurePoint = Vector3.zero;

        int reportGarrisonPost = -1;
        float reportGarrisonBody = 0f;
        int reportGarrisonHeadHits = 0;
        Vector3 reportGarrisonPoint = Vector3.zero;

        // One aim ray (captured pre-recoil) carries the inaccuracy; every
        // pellet then deviates within the fixed spread cone around it.
        float spreadRadius = Mathf.Tan(pelletSpreadAngle * 0.5f * Mathf.Deg2Rad);

        if (Burns)
        {
            Vector3 at = Physics.Raycast(aimRay, out RaycastHit wall, weaponData.range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? wall.point : aimRay.GetPoint(weaponData.range);
            FlameJet.Feed(muzzlePoint, shotStartPoint, at - shotStartPoint, Vector3.Distance(at, shotStartPoint), true, FlameSide);
        }

        for (int pellet = 0; pellet < pelletsPerShot; pellet++)
        {
            float spreadAngle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(0f, spreadRadius);
            float right = Mathf.Cos(spreadAngle) * radius, up = Mathf.Sin(spreadAngle) * radius;

            if (like != null && like.Fan > 0f)
            {
                Bf1Guns.PelletAt(pellet, Random.value, Random.value, out right, out up);
                right *= spreadRadius;
                up *= spreadRadius;
            }

            Vector3 pelletDirection = aimRay.direction + playerCamera.transform.right * right + playerCamera.transform.up * up;

            Ray ray = new Ray(aimRay.origin, pelletDirection.normalized);
            bool didHit = SoldierHitboxes.Raycast(ray, out RaycastHit hit, weaponData.range, out BodyPart part);

            NetworkObject pelletTarget = null;

            if (didHit)
            {
                pelletTarget = hit.collider.GetComponentInParent<NetworkObject>();

                if (pelletTarget == NetworkObject)
                {
                    pelletTarget = null;
                }

                if (pelletTarget != null)
                {
                    GetHitboxInfo(hit.collider, part, out float pelletMultiplier, out bool pelletHeadshot);

                    if (reportTarget == null)
                    {
                        reportTarget = pelletTarget;
                        reportEndPoint = hit.point;
                        reportNormal = hit.normal;
                    }

                    // Head and body pellets stay separate: headshots skip
                    // range falloff, body pellets do not.
                    if (pelletTarget == reportTarget)
                    {
                        if (pelletHeadshot)
                        {
                            reportHeadHits++;
                        }
                        else
                        {
                            reportBodyMultiplier += pelletMultiplier;
                        }
                    }
                }
                else if (hit.collider.GetComponentInParent<GarrisonBody>() is GarrisonBody garrisonBody && garrisonBody.PostIndex >= 0)
                {
                    // The first garrison soldier hit, reported on its own.
                    GetHitboxInfo(hit.collider, part, out float garrisonMultiplier, out bool garrisonHeadshot);

                    if (reportGarrisonPost < 0)
                    {
                        reportGarrisonPost = garrisonBody.PostIndex;
                        reportGarrisonPoint = hit.point;
                    }

                    if (garrisonBody.PostIndex == reportGarrisonPost)
                    {
                        if (garrisonHeadshot)
                        {
                            reportGarrisonHeadHits++;
                        }
                        else
                        {
                            reportGarrisonBody += garrisonMultiplier;
                        }
                    }
                }
                else
                {
                    FortificationStructure fortification = hit.collider.GetComponentInParent<FortificationStructure>();

                    if (fortification != null)
                    {
                        if (reportStructureId < 0)
                        {
                            reportStructureId = fortification.id;
                            reportStructurePoint = hit.point;
                        }

                        if (fortification.id == reportStructureId)
                        {
                            reportStructurePellets++;
                        }
                    }
                }
            }

            Vector3 pelletEnd = didHit ? hit.point : ray.origin + ray.direction * weaponData.range;
            StartCoroutine(ResolveShotAfterTravel(ray, didHit, hit, shotStartPoint, pelletEnd, pelletTarget));
        }

        byte structurePellets = (byte)Mathf.Clamp(reportStructurePellets, 0, 255);

        if (reportTarget != null)
        {
            ServerReportFire(aimRay.origin, shotStartPoint, reportEndPoint, true, reportNormal, reportTarget,
                reportBodyMultiplier, (byte)Mathf.Clamp(reportHeadHits, 0, 255),
                reportStructureId, structurePellets, reportStructurePoint, false);
        }
        else
        {
            // No networked victim: still report so the server spends the shell
            // and observers get the fire effects.
            Ray centerRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            ServerReportFire(aimRay.origin, shotStartPoint, shotStartPoint + centerRay.direction * weaponData.range, false, Vector3.zero, null,
                0f, 0, reportStructureId, structurePellets, reportStructurePoint, false);
        }

        if (reportGarrisonPost >= 0)
        {
            ServerReportGarrisonHit(aimRay.origin, reportGarrisonPoint, reportGarrisonPost, reportGarrisonBody,
                (byte)Mathf.Clamp(reportGarrisonHeadHits, 0, 255));
        }
    }

    private void UpdateRapidFirePenaltyForShot()
    {
        if (weaponData == null || !weaponData.useRapidFireAccuracyPenalty)
        {
            rapidFireChainShotIndex = 0;
            rapidFireCurrentPenaltyPercent = 0f;
            lastShotTime = Time.time;
            return;
        }

        if (Time.time - lastShotTime <= weaponData.rapidFireResetTime)
        {
            rapidFireChainShotIndex++;
        }
        else
        {
            rapidFireChainShotIndex = 0;
        }

        if (rapidFireChainShotIndex <= 0)
        {
            rapidFireCurrentPenaltyPercent = 0f;
        }
        else
        {
            float penalty = weaponData.rapidFireSecondShotPenalty - ((rapidFireChainShotIndex - 1) * weaponData.rapidFirePenaltyStep);
            rapidFireCurrentPenaltyPercent = Mathf.Max(weaponData.rapidFireMinimumPenalty, penalty);
        }

        lastShotTime = Time.time;
    }

    private IEnumerator ResolveShotAfterTravel(Ray ray, bool didHit, RaycastHit hit, Vector3 shotStartPoint, Vector3 shotEndPoint, NetworkObject targetObject, bool charged = false)
    {
        float travelDistance = didHit ? Vector3.Distance(shotStartPoint, shotEndPoint) : weaponData.range;
        float travelTime = charged ? FlameRules.ShotTravel(Vector3.Distance(shotStartPoint, shotEndPoint)) : GetBulletTravelTime(travelDistance);

        if (charged) FlameBolt.Fly(shotStartPoint, shotEndPoint, travelTime, didHit, FlameSide, true);
        if (!Burns) Tracer.Show(shotStartPoint, shotEndPoint, travelTime, true);

        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
        }

        // Fire leaves no holes and throws nobody about.
        if (Burns)
        {
            GarrisonBody burnt = targetObject == null && didHit && hit.collider != null ? hit.collider.GetComponentInParent<GarrisonBody>() : null;
            if (targetObject != null || burnt != null) ExpectHit(targetObject, burnt);
            yield break;
        }

        SoldierRagdoll.Shot(shotStartPoint, shotEndPoint, pelletsPerShot > 1 ? 0.35f : 1f);

        if (!didHit)
        {
            Debug.Log("Missed.");
            yield break;
        }

        if (hit.collider == null)
        {
            yield break;
        }

        SpawnBulletImpact(hit.point, hit.normal, hit.collider);

        Debug.Log("Hit: " + hit.collider.name);

        if (targetObject != null)
        {
            // Networked target: the server applies damage and sends the hit
            // marker back via TargetRpc.
            ExpectHit(targetObject, null);
            yield break;
        }

        // Player-built structures: damage was reported with the shot itself
        // and is computed and applied by the server. Garrison soldiers too
        // (ServerReportGarrisonHit).
        GarrisonBody garrisonMan = hit.collider.GetComponentInParent<GarrisonBody>();

        if (hit.collider.GetComponentInParent<FortificationStructure>() != null || garrisonMan != null)
        {
            ExpectHit(null, garrisonMan);
            yield break;
        }

        HealthComponent health = hit.collider.GetComponentInParent<HealthComponent>();

        if (health != null)
        {
            PlayerTeam targetTeam = health.GetComponentInParent<PlayerTeam>();

            if (IsFriendlyFireBlocked(targetTeam))
            {
                if (showFriendlyFireDebugLogs)
                {
                    Debug.Log("Friendly fire blocked on " + health.gameObject.name);
                }

                yield break;
            }

            GetHitboxInfo(hit.collider, BodyPart.None, out float damageMultiplier, out bool isHeadshot);

            float shotDistance = Vector3.Distance(shotStartPoint, shotEndPoint);
            float finalDamage = GetBaseDamageAtDistance(shotDistance, isHeadshot) * damageMultiplier;
            bool killedTarget = health.TakeDamage(finalDamage);

            if (killedTarget && isHeadshot)
            {
                HelmetPopOff helmetPopOff = health.GetComponent<HelmetPopOff>();

                if (helmetPopOff != null)
                {
                    helmetPopOff.PopOff(ray.direction);
                }
            }

            if (hitMarkerUI != null)
            {
                hitMarkerUI.ShowHitMarker(finalDamage, killedTarget, isHeadshot);
            }
        }
        else
        {
            Debug.LogWarning("No HealthComponent found on " + hit.collider.name + " or its parents.");
        }
    }

    // What a round would have done had it connected at this range. Drives
    // suppression: how badly a near-miss rattles you scales with how badly
    // it could have hurt you.
    public float GetPotentialDamageAt(float distance)
    {
        return GetBaseDamageAtDistance(distance, false);
    }

    // The same figure scaled by the weapon's own suppression character, so a
    // sniper round unsettles far more than its damage alone would suggest.
    public float GetSuppressionWeightAt(float distance)
    {
        return GetPotentialDamageAt(distance) * suppressionMultiplier;
    }

    // Base (pre-hitbox-multiplier) damage at a given shot distance. Headshots
    // ignore falloff and always use the close-range value, so they stay
    // rewarding at any range.
    private float GetBaseDamageAtDistance(float distance, bool isHeadshot)
    {
        if (weaponData == null)
        {
            return 0f;
        }

        // There it falls off for the head as well.
        if (like != null)
        {
            return like.DamageAt(distance);
        }

        if (isHeadshot || damageMid < 0f)
        {
            return weaponData.damage;
        }

        if (distance <= closeRangeEnd)
        {
            return weaponData.damage;
        }

        if (distance <= midRangeEnd)
        {
            return damageMid;
        }

        return damageLong >= 0f ? damageLong : damageMid;
    }

    // The small mark at once, for a joined player: the server's answer is a ping away. Look
    // only. Not for whom a hit does nothing as far as this computer knows.
    private void ExpectHit(NetworkObject target, GarrisonBody garrisonMan)
    {
        if (hitMarkerUI == null || IsServerInitialized)
        {
            return;
        }

        bool counts = false;

        if (target != null)
        {
            counts = target.TryGetComponent(out PlayerNetworkHealth man) && man.LooksHittable
                && !IsFriendlyFireBlocked(target.GetComponent<PlayerTeam>());
        }
        else if (garrisonMan != null && garrisonMan.PostIndex >= 0 && GarrisonManager.Instance != null)
        {
            counts = GarrisonManager.Instance.StateOf(garrisonMan.PostIndex) == GarrisonManager.PostState.Manned
                && (shooterTeam == null || GarrisonManager.Instance.TeamOf(garrisonMan.PostIndex) != shooterTeam.team);
        }

        if (counts)
        {
            hitMarkerUI.ShowExpectedHit();
        }
    }

    public bool IsFriendlyFireBlocked(PlayerTeam targetTeam)
    {
        if (allowFriendlyFire)
        {
            return false;
        }

        if (shooterTeam == null || targetTeam == null)
        {
            return false;
        }

        if (shooterTeam.team == Team.Neutral || targetTeam.team == Team.Neutral)
        {
            return false;
        }

        return shooterTeam.team == targetTeam.team;
    }

    private float GetBulletTravelTime(float distance)
    {
        if (weaponData == null || !weaponData.useBulletTravelTime)
        {
            return 0f;
        }

        if (weaponData.muzzleVelocity <= 0f)
        {
            return 0f;
        }

        float travelTime = distance / weaponData.muzzleVelocity;

        return Mathf.Max(weaponData.minimumBulletTravelTime, travelTime);
    }

    private bool IsHeadshot(Collider hitCollider)
    {
        string colliderName = hitCollider.name.ToLower();

        return colliderName.Contains("head");
    }

    private Ray GetShotRay(float spread = 1f)
    {
        Ray centerRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        float inaccuracyAngle = CurrentInaccuracyAngle * spread;

        if (inaccuracyAngle <= 0f)
        {
            return centerRay;
        }

        float randomAngle = Random.Range(0f, Mathf.PI * 2f);
        float randomRadius = Random.Range(0f, Mathf.Tan(inaccuracyAngle * Mathf.Deg2Rad));

        Vector3 spreadDirection = centerRay.direction;
        spreadDirection += playerCamera.transform.right * Mathf.Cos(randomAngle) * randomRadius;
        spreadDirection += playerCamera.transform.up * Mathf.Sin(randomAngle) * randomRadius;
        spreadDirection.Normalize();

        return new Ray(centerRay.origin, spreadDirection);
    }

    // Its own source: each shot sets the pitch, which must not bend the bolt
    // and reload sounds.
    private AudioSource fireSource;

    private void PlayFireSound()
    {
        AudioClip shot = WeaponSounds.NextShot(Weapon, weaponData.fireSound, out float volume, out float pitch);

        if (shot == null || audioSource == null)
        {
            return;
        }

        if (fireSource == null)
        {
            fireSource = gameObject.AddComponent<AudioSource>();
            fireSource.playOnAwake = false;
            fireSource.spatialBlend = 0f;
            fireSource.priority = 0; // whatever else is going on
        }

        fireSource.pitch = pitch;
        fireSource.PlayOneShot(shot, weaponData.fireSoundVolume * volume * GameSettings.Volume(SoundCategory.Weapons));
    }

    // Each part of it as it is seen to happen: bolt, clip, magazine, every single shell.
    private IEnumerator ReloadSounds(float seconds, int shells)
    {
        WeaponVisuals visuals = WeaponVisuals.Load();
        WeaponVisuals.WorldWeapon gun = visuals != null && TryGetComponent(out PlayerNetworkSetup setup)
            ? visuals.GetWorld(Weapon, setup.AssignedTeam) : null;
        bool magazine = gun != null && gun.grips != null && gun.grips.HasMagazine;
        float begun = Time.time;

        foreach (GunSoundMoment moment in GunSoundRules.Reload(seconds, shellByShellReload ? shells : 0, fireMode == WeaponFireMode.BoltAction, magazine))
        {
            WeaponSounds.Part part = WeaponSounds.Pick(moment.Sound);

            if (part == null)
            {
                continue;
            }

            float wait = begun + moment.At - part.beat - Time.time;

            if (wait > 0f)
            {
                yield return new WaitForSeconds(wait);
            }

            PlayPart(part.clip, weaponData.reloadSoundVolume * part.volume);
        }

        reloadSounds = null;
    }

    private void StopReloadSounds()
    {
        if (reloadSounds != null)
        {
            StopCoroutine(reloadSounds);
            reloadSounds = null;
        }
    }

    private IEnumerator PumpSound()
    {
        WeaponSounds.Part part = WeaponSounds.Pick(GunSound.Pump);

        if (part == null || weaponData == null)
        {
            yield break;
        }

        yield return new WaitForSeconds(Mathf.Max(0f, HeldActionRules.PumpDelay + HeldActionRules.PumpTakes(weaponData.boltCycleTime) * HeldActionRules.PumpOpen - part.beat));

        // Put away, or being loaded already: he never pumped it.
        if (!IsOwner || (enabled && !isReloading))
        {
            PlayPart(part.clip, weaponData.boltCycleSoundVolume * part.volume);
        }
    }

    // In his own ears, or where he stands.
    private void PlayPart(AudioClip clip, float volume)
    {
        volume *= GameSettings.Volume(SoundCategory.Weapons);

        if (!IsOwner)
        {
            AudioSource.PlayClipAtPoint(clip, transform.position + Vector3.up * 1.5f, volume);
        }
        else if (audioSource != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
    }

    // The bolt's own recording: its first click falls on the bolt drawn all the way back, the
    // second, 0.2 s on, on its going home.
    private const float BoltSoundBeat = 0.04f;

    private float BoltSoundDelay => HeldActionRules.BoltDelay
        + HeldActionRules.BoltSeconds(weaponData.boltCycleTime) * HeldActionRules.BoltBack - BoltSoundBeat;

    private void PlayBoltCycleSound()
    {
        if (weaponData.boltCycleSound == null || audioSource == null)
        {
            return;
        }

        audioSource.PlayOneShot(weaponData.boltCycleSound, weaponData.boltCycleSoundVolume * GameSettings.Volume(SoundCategory.Weapons));
    }

    // The case comes out as the bolt or the pump is pulled back, or with the shot on
    // everything that loads itself.
    private IEnumerator EjectBrass()
    {
        if (weaponData == null)
        {
            yield break;
        }

        if (fireMode == WeaponFireMode.BoltAction)
        {
            yield return new WaitForSeconds(HeldActionRules.BoltDelay
                + HeldActionRules.BoltSeconds(weaponData.boltCycleTime) * BoltOpenShare);
        }
        else if (WeaponProfiles.IsShotgun(Weapon))
        {
            yield return new WaitForSeconds(HeldActionRules.PumpDelay + HeldActionRules.PumpTakes(weaponData.boltCycleTime) * HeldActionRules.PumpOpen);
        }

        Vector3 breech;
        Quaternion frame;

        if (IsOwner)
        {
            FirstPersonView view = GetComponent<FirstPersonView>();

            if (view == null || !view.ResolveHeld(out FirstPersonView.Held held) || !held.weapon
                || held.model == null || held.grips == null || !held.grips.valid)
            {
                yield break;
            }

            held.grips.Breech(held.model, out breech, out frame);
        }
        else
        {
            SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

            if (soldier == null || !soldier.TryGetBreech(out breech, out frame))
            {
                yield break;
            }
        }

        SpentBrass.Eject(Weapon, breech, frame, weaponData.fireSoundVolume);
    }

    // Share of the bolt's stroke at which the breech is open.
    private const float BoltOpenShare = 0.42f;

    // For the film of the last kill (KillFilm).
    private void NoteShot()
    {
        SoldierTracks.NoteShot(GetComponent<PlayerNetworkSetup>(), fireMode == WeaponFireMode.BoltAction, weaponData != null ? weaponData.boltCycleTime : 1f);
    }

    private void SpawnMuzzleFlash()
    {
        if (muzzleFlashPrefab == null || muzzlePoint == null)
        {
            return;
        }

        if (!WeaponProfiles.IsSilenced(Weapon)) MuzzleFlash.Show(muzzleFlashPrefab, muzzlePoint, muzzlePoint.position, muzzlePoint.forward);
    }

    // Dirt, wood, stone, metal, sandbags or a man: ImpactEffects tells. The
    // other players only get the point, and look up what is there; nothing
    // there any more means the man who was hit has moved on.
    private void SpawnBulletImpact(Vector3 point, Vector3 normal, Collider struck)
    {
        ImpactEffects.Play(point, normal, struck, ImpactSurface.Flesh, bulletImpactPrefab, bulletImpactLifetime);
    }

    // Where it went through cover on the way.
    private static readonly System.Collections.Generic.List<Piercing.Hole> holes = new System.Collections.Generic.List<Piercing.Hole>();

    private void ShowHoles(Vector3 from, Vector3 to)
    {
        float depth = PierceRules.DepthOf(Weapon);
        if (depth <= 0f || FrontAmbience.Headless) return;
        holes.Clear();
        Piercing.Reaches(from, to, depth, holes);
        foreach (Piercing.Hole hole in holes) SpawnBulletImpact(hole.at, hole.normal, hole.what);
    }

    // Nothing solid between, or nothing that this gun does not go through.
    private bool ServerReaches(Vector3 from, Vector3 to) =>
        ServerValidation.HasLineOfSight(from, to) || (PierceRules.DepthOf(Weapon) > 0f && Piercing.Reaches(from, to, PierceRules.DepthOf(Weapon) + 0.15f));

    private IEnumerator CycleBolt()
    {
        isCyclingBolt = true;

        float delay = Mathf.Clamp(BoltSoundDelay, 0f, weaponData.boltCycleTime);

        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        // Semi-auto weapons reuse this coroutine purely as the fire interval (automatic
        // ones have nextAutomaticShotAt); only real bolt actions get the bolt sound.
        if (fireMode == WeaponFireMode.BoltAction)
        {
            PlayBoltCycleSound();
        }

        float remainingTime = weaponData.boltCycleTime - delay;

        if (remainingTime > 0f)
        {
            yield return new WaitForSeconds(remainingTime);
        }

        isCyclingBolt = false;
    }

    private void TryReload()
    {
        if (isReloading)
        {
            return;
        }

        if (playerController != null && playerController.IsSprinting)
        {
            Debug.Log("Cannot reload while sprinting.");
            return;
        }

        if (currentAmmo >= weaponData.clipSize)
        {
            Debug.Log("Clip already full.");
            return;
        }

        if (reserveAmmo <= 0)
        {
            Debug.Log("No reserve ammo.");
            return;
        }

        FirstPersonView firstPerson = GetComponent<FirstPersonView>();

        if (firstPerson != null && firstPerson.HandsAtWork)
        {
            return;
        }

        int shells = Mathf.Min(weaponData.clipSize - currentAmmo, reserveAmmo);
        float each = ReloadTime(currentAmmo, shells), seconds = HeldActionRules.ReloadSeconds(each, shells, shellByShellReload);
        reloadRoutine = StartCoroutine(Reload(each));
        StopReloadSounds();
        reloadSounds = StartCoroutine(ReloadSounds(seconds, shells));
        ServerReportReload();

        if (firstPerson != null)
        {
            firstPerson.PlayReload(seconds,
                HeldActionRules.ReloadStrokes(shells, shellByShellReload), fireMode == WeaponFireMode.BoltAction);
        }
    }

    // For all of it, or for each shell of one loaded shell by shell.
    private float ReloadTime(int left, int missing)
    {
        if (!ShootsLikeIt)
        {
            return weaponData.reloadTime;
        }

        float ours = HeldActionRules.ReloadSeconds(weaponData.reloadTime, missing, shellByShellReload);
        return like.ReloadSeconds(left, missing, ours) / (shellByShellReload ? Mathf.Max(1, missing) : 1);
    }

    private IEnumerator Reload(float each)
    {
        isReloading = true;
        reloadedSoFar = 0;
        Debug.Log("Reloading...");

        if (shellByShellReload)
        {
            // Tube-fed: one shell per reloadTime until full or dry.
            while (currentAmmo < weaponData.clipSize && reserveAmmo > 0)
            {
                yield return new WaitForSeconds(each);

                currentAmmo++;
                reserveAmmo--;
                reloadedSoFar++;
            }
        }
        else
        {
            yield return new WaitForSeconds(each);

            int ammoNeeded = weaponData.clipSize - currentAmmo;
            int ammoToLoad = Mathf.Min(ammoNeeded, reserveAmmo);

            currentAmmo += ammoToLoad;
            reserveAmmo -= ammoToLoad;
        }

        isReloading = false;

        Debug.Log("Reloaded. Ammo: " + currentAmmo + "/" + reserveAmmo);
    }

    // He runs, takes something else in hand, goes down, needs his hands: the reload is over.
    // Shells already pushed in stay in; a clip or a magazine only counts once it is done.
    // Nothing is lost.
    public void BreakOffReload()
    {
        if (!isReloading)
        {
            return;
        }

        if (reloadRoutine != null)
        {
            StopCoroutine(reloadRoutine);
        }

        isReloading = false;
        StopReloadSounds();
        Debug.Log("Reload broken off. Ammo: " + currentAmmo + "/" + reserveAmmo);

        if (TryGetComponent(out FirstPersonView firstPerson))
        {
            firstPerson.StopReload();
        }

        if (IsSpawned)
        {
            ServerReportReloadStopped((byte)Mathf.Clamp(reloadedSoFar, 0, 255));
        }
    }

    // part: from SoldierHitboxes.Raycast.
    private void GetHitboxInfo(Collider hitCollider, BodyPart part, out float damageMultiplier, out bool isHeadshot)
    {
        // An elite's helmet, mask or hood, past the hitbox of the head inside it.
        if (part == BodyPart.Head && !BotClient.Running)
        {
            damageMultiplier = WeaponProfiles.HeadTimes(Weapon, headshotDamageMultiplier);
            isHeadshot = true;
            return;
        }

        // Bots score no headshots.
        if (part != BodyPart.None || BotClient.Running)
        {
            damageMultiplier = WeaponProfiles.PartShare(Weapon, part);
            isHeadshot = false;
            return;
        }

        HitboxDamageZone damageZone = hitCollider.GetComponent<HitboxDamageZone>();

        if (damageZone == null)
        {
            damageZone = hitCollider.GetComponentInParent<HitboxDamageZone>();
        }

        if (damageZone != null)
        {
            isHeadshot = damageZone.countsAsHeadshot;
            damageMultiplier = damageZone.damageMultiplier;
        }
        else
        {
            isHeadshot = IsHeadshot(hitCollider);
            damageMultiplier = isHeadshot ? headshotDamageMultiplier : 1f;
        }

        if (isHeadshot)
        {
            damageMultiplier = WeaponProfiles.HeadTimes(Weapon, damageMultiplier);
        }
    }

    // aimOrigin is the camera ray origin the client raycast from; it drives
    // validation, falloff, and travel time. shotStartPoint is the muzzle and
    // is only used for visuals. Damage is computed here from per-pellet head
    // hit counts and summed body multipliers — the client never sends a
    // damage figure.
    [ServerRpc]
    private void ServerReportFire(Vector3 aimOrigin, Vector3 shotStartPoint, Vector3 shotEndPoint, bool didHit, Vector3 hitNormal,
        NetworkObject targetObject, float bodyMultiplier, byte headHits, int structureId, byte structurePellets, Vector3 structureHitPoint, bool charged)
    {
        if (weaponData == null)
        {
            return;
        }

        if (!ServerValidation.IsFinite(aimOrigin) || !ServerValidation.IsFinite(shotStartPoint)
            || !ServerValidation.IsFinite(shotEndPoint) || !ServerValidation.IsFinite(hitNormal)
            || !ServerValidation.IsFinite(structureHitPoint) || !ServerValidation.IsFinite(bodyMultiplier))
        {
            Debug.Log("[Rifle Server] Shot rejected: non-finite values.");
            return;
        }

        // Downed and dead players cannot shoot.
        if (!ShooterIsAlive)
        {
            return;
        }

        int cost = charged ? FlameRules.ChargeFuel : 1;

        if (serverIsReloading || serverCurrentAmmo < cost)
        {
            Debug.Log("[Rifle Server] Shot rejected: reloading or out of ammo (" + serverCurrentAmmo + ").");
            return;
        }

        if (charged && (!Burns || !FlameRules.HeldLongEnough(Time.time - serverLastFlameAt)))
        {
            Debug.Log("[Rifle Server] Shot rejected: not charged for long enough.");
            return;
        }

        float jitterSlack = (float)TimeManager.TickDelta + ServerFireJitterAllowance;

        if (Time.time < serverNextShotDueTime - jitterSlack)
        {
            Debug.Log("[Rifle Server] Shot rejected: fired faster than the weapon's fire interval allows.");
            return;
        }

        Vector3 approximateEyePosition = transform.position + Vector3.up * ApproximateEyeHeight;

        if (Vector3.Distance(approximateEyePosition, aimOrigin) > ServerShotOriginTolerance
            || Vector3.Distance(approximateEyePosition, shotStartPoint) > ServerShotOriginTolerance)
        {
            Debug.Log("[Rifle Server] Shot rejected: origin too far from player (" + Vector3.Distance(approximateEyePosition, aimOrigin).ToString("F1") + "m).");
            return;
        }

        float shotDistance = Vector3.Distance(aimOrigin, shotEndPoint);

        if (didHit && shotDistance > RangeOf(charged) * ServerRangeTolerance)
        {
            Debug.Log("[Rifle Server] Shot rejected: hit beyond weapon range.");
            return;
        }

        // Attacking forfeits spawn protection — but only a shot that was
        // actually fired, not one the checks above threw out.
        if (lifeHealth != null)
        {
            lifeHealth.ServerCancelSpawnProtection();
        }

        serverCurrentAmmo -= cost;
        serverNextShotDueTime = Mathf.Max(serverNextShotDueTime, Time.time - jitterSlack) + (charged ? FlameRules.ShotRest : weaponData.boltCycleTime);
        serverGarrisonHitAllowed = true;
        serverGarrisonHitCharged = charged;

        ObserversPlayFireEffects(shotStartPoint, shotEndPoint, didHit, hitNormal, charged);

        if (Burns)
        {
            ServerFlames(aimOrigin, shotEndPoint, didHit ? targetObject : null, didHit, charged);
        }
        else
        {
            // Rounds cracking past an enemy suppress them, hit or miss — a hit
            // just counts for more.
            PlayerSuppression.ServerApplyShotSuppression(this, shotStartPoint, shotEndPoint,
                shooterTeam != null ? shooterTeam.team : Team.Neutral, OwnerId,
                didHit ? targetObject : null);
        }

        if (structureId >= 0 && structurePellets > 0)
        {
            ServerTryStructureHit(aimOrigin, structureId, structurePellets, structureHitPoint, charged);
        }

        if (!didHit || targetObject == null || targetObject == NetworkObject)
        {
            return;
        }

        if (!ServerHitIsNearTarget(targetObject, shotEndPoint))
        {
            return;
        }

        if (!ServerReaches(aimOrigin, shotEndPoint))
        {
            Debug.Log("[Rifle Server] Hit rejected: no line of sight to the impact.");
            return;
        }

        int pellets = PelletsOf(charged);
        int clampedHeadHits = Mathf.Min(headHits, pellets);
        float clampedBodyMultiplier = Mathf.Clamp(bodyMultiplier, 0f, (pellets - clampedHeadHits) * ServerMaxBodyMultiplier);

        if (clampedHeadHits == 0 && clampedBodyMultiplier <= 0f)
        {
            return;
        }

        StartCoroutine(ServerApplyHitAfterTravel(Owner, targetObject, aimOrigin, shotEndPoint, shotDistance, clampedBodyMultiplier, clampedHeadHits, charged));
    }

    // The impact has to be near the target: within 2.5 m of where it is now
    // (the original rule) or within serverHitHistoryTolerance of where it was
    // while the shooter could see it (the position history). The loose 2.5 m
    // only ever applies to the current position, so a client claiming a huge
    // ping gains nothing from it. Hits that pass only on the 2.5 m rule are
    // logged so playtests show whether the tighter history check would hold;
    // strictHitHistory turns them away instead.
    private bool ServerHitIsNearTarget(NetworkObject targetObject, Vector3 impact)
    {
        float current = ServerValidation.DistanceToBody(targetObject.transform, impact);
        float recent = ServerValidation.DistanceToRecentBody(targetObject, impact, Owner, out double lookBack);

        if (current > ServerHitTargetTolerance && recent > serverHitHistoryTolerance)
        {
            Debug.Log("[Rifle Server] Hit rejected: impact is not near the target (" + current.ToString("0.0") + " m now, "
                + (float.IsPositiveInfinity(recent) ? "no history" : recent.ToString("0.0") + " m in the last "
                + (lookBack * 1000.0).ToString("0") + " ms") + ").");
            return false;
        }

        // Downed bodies lie flat, so the upright body axis says nothing about
        // them; the loose rule covers them as before.
        PlayerNetworkHealth targetHealth = targetObject.GetComponent<PlayerNetworkHealth>();
        bool downed = targetHealth != null && targetHealth.IsDowned;

        if (float.IsPositiveInfinity(recent) || recent <= serverHitHistoryTolerance || downed)
        {
            return true;
        }

        if (strictHitHistory)
        {
            Debug.Log("[Rifle Server] Hit rejected: " + recent.ToString("0.0") + " m from the target in the last "
                + (lookBack * 1000.0).ToString("0") + " ms (strict history check).");
            return false;
        }

        Debug.Log("[Rifle Server] Hit accepted on the 2.5 m rule only: " + recent.ToString("0.0")
            + " m from the target in the last " + (lookBack * 1000.0).ToString("0") + " ms.");
        return true;
    }

    private void ServerTryStructureHit(Vector3 aimOrigin, int structureId, int pellets, Vector3 hitPoint, bool charged)
    {
        if (FortificationManager.Instance == null)
        {
            return;
        }

        float distance = Vector3.Distance(aimOrigin, hitPoint);

        if (distance > RangeOf(charged) * ServerRangeTolerance
            || !FortificationManager.Instance.ServerIsPointNearStructure(structureId, hitPoint)
            || !ServerReaches(aimOrigin, hitPoint))
        {
            Debug.Log("[Rifle Server] Structure hit rejected.");
            return;
        }

        int pelletCount = Mathf.Min(pellets, PelletsOf(charged));
        float damage = DamageOf(charged, distance, false) * pelletCount;

        StartCoroutine(ServerApplyStructureHitAfterTravel(structureId, damage, distance, charged));
    }

    private IEnumerator ServerApplyStructureHitAfterTravel(int structureId, float damage, float distance, bool charged)
    {
        float travelTime = TravelOf(charged, distance);

        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
        }

        if (FortificationManager.Instance == null)
        {
            yield break;
        }

        PlayerNetworkSetup setup = GetComponent<PlayerNetworkSetup>();
        Team team = setup != null ? setup.AssignedTeam : (shooterTeam != null ? shooterTeam.team : Team.Neutral);

        // A heavy round is still a bullet: sandbags and earth take most of it, as of any other.
        bool heavy = Weapon == WeaponId.TankGewehr;
        FortificationManager.Instance.ServerDamageStructureDirect(structureId, heavy ? damage * EliteRules.TankGewehrOnWalls : damage,
            DamageRules.Of(Weapon), team, setup);
    }

    // How this weapon throws the man it kills.
    private RagdollCause PushOf(bool headshot, bool charged)
    {
        return Burns && !charged ? RagdollCause.Slump : headshot ? RagdollCause.Headshot : pelletsPerShot > 1 && !charged ? RagdollCause.Buckshot : RagdollCause.Bullet;
    }

    // How hard: by the damage of the bullet (RagdollRules), whatever it hit; by all of it for buckshot.
    private float PushStrength(float distance, bool headshot, float dealt, bool charged) =>
        charged ? RagdollRules.ShotStrength(FlameRules.ShotDamage) : pelletsPerShot > 1 && !headshot ? RagdollRules.BuckshotStrength(dealt) : RagdollRules.ShotStrength(GetBaseDamageAtDistance(distance, headshot) * (pelletsPerShot > 1 ? 7.5f : 1f));

    private IEnumerator ServerApplyHitAfterTravel(NetworkConnection shooter, NetworkObject targetObject, Vector3 shotOrigin, Vector3 impactPoint, float shotDistance, float bodyMultiplier, int headHits, bool charged)
    {
        float travelTime = TravelOf(charged, shotDistance);

        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
        }

        if (targetObject == null)
        {
            yield break;
        }

        PlayerTeam targetTeam = targetObject.GetComponentInChildren<PlayerTeam>(true);

        if (IsFriendlyFireBlocked(targetTeam))
        {
            yield break;
        }

        // Body pellets take range falloff; head pellets do not. 
        bool isHeadshot = headHits > 0;
        EliteKind struck = targetObject.TryGetComponent(out PlayerNetworkSetup struckSetup) ? struckSetup.Elite : EliteKind.None;
        float finalDamage = DamageOf(charged, shotDistance, false) * bodyMultiplier
            + DamageOf(charged, shotDistance, true) * EliteRules.HeadMultiplier(struck, WeaponProfiles.HeadTimes(Weapon, headshotDamageMultiplier)) * headHits;
        bool killedTarget = false;
        bool helmetOff = false;

        PlayerNetworkHealth playerHealth = targetObject.GetComponent<PlayerNetworkHealth>();

        if (playerHealth != null)
        {
            // Dead or spawn-protected: the round does nothing, so the shooter
            // must not see a hit marker for it either.
            if (!playerHealth.ServerCanTakeDamage)
            {
                yield break;
            }

            string weaponName = weaponData != null && !string.IsNullOrEmpty(weaponData.weaponName) ? weaponData.weaponName : "Rifle";
            bool wasAlive = playerHealth.State == PlayerLifeState.Alive;
            if (Burns) playerHealth.ServerIgnite(EliteRules.FlameBurnPerSecond, EliteRules.FlameBurnSeconds, GetComponent<PlayerNetworkSetup>());
            playerHealth.ServerNotePush(SoldierRagdoll.PushFor(PushOf(isHeadshot, charged), impactPoint - shotOrigin, PushStrength(shotDistance, isHeadshot, finalDamage, charged)), isHeadshot);
            killedTarget = playerHealth.ServerTakeDamage(finalDamage, shotOrigin, GetComponent<PlayerNetworkSetup>(), weaponName, DamageRules.Of(Weapon));
            finalDamage = playerHealth.ServerLanded;
            helmetOff = PlayerNetworkSetup.HelmetComesOff(isHeadshot, wasAlive, killedTarget, playerHealth.State);
        }
        else
        {
            HealthComponent health = targetObject.GetComponentInChildren<HealthComponent>(true);

            if (health != null)
            {
                if (health.IsDead)
                {
                    yield break;
                }

                killedTarget = health.TakeDamage(finalDamage);
            }
        }

        // Death effect on the man who took it: his last moments white out.
        if (killedTarget && isHeadshot)
        {
            PlayerSuppression.ServerApplyHeadshotKillEffect(targetObject);
        }

        // A headshot that drops him (downed or dead) knocks his helmet off.
        if (helmetOff)
        {
            PlayerNetworkSetup victimSetup = targetObject.GetComponent<PlayerNetworkSetup>();

            if (victimSetup != null)
            {
                victimSetup.ServerNotifyHelmetPop((impactPoint - shotOrigin).normalized);
            }
        }

        if (shooter != null && shooter.IsActive)
        {
            TargetHitConfirmed(shooter, finalDamage, killedTarget, isHeadshot);
        }
    }

    // ---- Garrison soldiers ----
    // They are not NetworkObjects, so a hit on one comes by post index in
    // its own report, right after the shot's ServerReportFire (same reliable
    // channel, so in order). One per accepted shot.
    private bool serverGarrisonHitAllowed, serverGarrisonHitCharged;

    [ServerRpc]
    private void ServerReportGarrisonHit(Vector3 aimOrigin, Vector3 impact, int post, float bodyMultiplier, byte headHits)
    {
        if (!serverGarrisonHitAllowed || weaponData == null)
        {
            return;
        }

        serverGarrisonHitAllowed = false;
        bool charged = serverGarrisonHitCharged;
        GarrisonManager garrison = GarrisonManager.Instance;

        if (garrison == null || !ServerValidation.IsFinite(aimOrigin) || !ServerValidation.IsFinite(impact)
            || !ServerValidation.IsFinite(bodyMultiplier))
        {
            return;
        }

        Vector3 approximateEyePosition = transform.position + Vector3.up * ApproximateEyeHeight;
        float shotDistance = Vector3.Distance(aimOrigin, impact);

        if (Vector3.Distance(approximateEyePosition, aimOrigin) > ServerShotOriginTolerance
            || shotDistance > RangeOf(charged) * ServerRangeTolerance)
        {
            return;
        }

        if (!garrison.ServerIsHitNearPost(post, impact))
        {
            Debug.Log("[Rifle Server] Garrison hit rejected: impact is not on the soldier.");
            return;
        }

        if (!ServerReaches(aimOrigin, impact))
        {
            Debug.Log("[Rifle Server] Garrison hit rejected: no line of sight to the impact.");
            return;
        }

        int pellets = PelletsOf(charged);
        int clampedHeadHits = Mathf.Min(headHits, pellets);
        float clampedBodyMultiplier = Mathf.Clamp(bodyMultiplier, 0f, (pellets - clampedHeadHits) * ServerMaxBodyMultiplier);

        if (clampedHeadHits == 0 && clampedBodyMultiplier <= 0f)
        {
            return;
        }

        StartCoroutine(ServerApplyGarrisonHitAfterTravel(Owner, post, shotDistance, clampedBodyMultiplier, clampedHeadHits, charged));
    }

    private IEnumerator ServerApplyGarrisonHitAfterTravel(NetworkConnection shooter, int post, float shotDistance, float bodyMultiplier, int headHits, bool charged)
    {
        float travelTime = TravelOf(charged, shotDistance);

        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
        }

        GarrisonManager garrison = GarrisonManager.Instance;

        if (garrison == null)
        {
            yield break;
        }

        float finalDamage = DamageOf(charged, shotDistance, false) * bodyMultiplier
            + DamageOf(charged, shotDistance, true) * EliteRules.HeadMultiplier(garrison.EliteAt(post), WeaponProfiles.HeadTimes(Weapon, headshotDamageMultiplier)) * headHits;
        PlayerNetworkSetup setup = GetComponent<PlayerNetworkSetup>();
        Team team = setup != null ? setup.AssignedTeam : (shooterTeam != null ? shooterTeam.team : Team.Neutral);

        // Own side's garrison takes nothing (and shows no marker).
        Vector3 push = SoldierRagdoll.PushFor(PushOf(headHits > 0, charged), garrison.PostPosition(post) - transform.position, PushStrength(shotDistance, headHits > 0, finalDamage, charged));

        if (Burns)
        {
            garrison.ServerIgnitePost(post, EliteRules.FlameBurnPerSecond, EliteRules.FlameBurnSeconds, team, BurnReport(setup));
        }


        if (!garrison.ServerDamagePost(post, finalDamage, team, out bool killed, DamageRules.Of(Weapon), transform.position, push, headHits > 0))
        {
            yield break;
        }

        if (killed && headHits > 0)
        {
            garrison.ServerPopHelmet(post, transform.position);
        }

        if (shooter != null && shooter.IsActive)
        {
            TargetHitConfirmed(shooter, garrison.ServerLanded, killed, headHits > 0);
        }
    }

    [TargetRpc]
    private void TargetHitConfirmed(NetworkConnection connection, float damage, bool killedTarget, bool isHeadshot)
    {
        if (hitMarkerUI != null)
        {
            hitMarkerUI.ShowHitMarker(damage, killedTarget, isHeadshot);
        }
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayFireEffects(Vector3 shotStartPoint, Vector3 shotEndPoint, bool didHit, Vector3 hitNormal, bool charged)
    {
        SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

        if (soldier != null)
        {
            soldier.PlayFire(fireMode == WeaponFireMode.BoltAction, weaponData != null ? weaponData.boltCycleTime : 1f);
        }

        if (TryGetComponent(out PlayerNetworkHealth shooter))
        {
            shooter.SeenShooting();
        }

        NoteShot();
        GameObject gun = soldier != null ? soldier.HeldInstance(soldier.HeldSlot) : null;

        if (charged)
        {
            Vector3 mouth = gun != null && gun.activeInHierarchy ? MuzzleFlash.TipOf(gun, (shotEndPoint - shotStartPoint).normalized, gun.transform.position) : shotStartPoint;
            FlameBolt.Fly(mouth, shotEndPoint, FlameRules.ShotTravel(Vector3.Distance(shotStartPoint, shotEndPoint)), didHit, FlameSide, false);
            return;
        }

        if (Burns)
        {
            othersBurnedAt = Time.time;

            if (gun != null && gun.activeInHierarchy)
            {
                Vector3 ahead = shotEndPoint - shotStartPoint;
                bool stopped = Physics.Raycast(shotStartPoint, ahead, out RaycastHit wall, WeaponProfiles.FlameRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                FlameJet.Feed(gun.transform, MuzzleFlash.TipOf(gun, ahead.normalized, gun.transform.position), ahead, stopped ? wall.distance : WeaponProfiles.FlameRange, false, FlameSide);
            }

            return;
        }

        if (gun != null && gun.activeInHierarchy && !WeaponProfiles.IsSilenced(Weapon))
        {
            Vector3 way = (shotEndPoint - shotStartPoint).normalized;
            MuzzleFlash.Show(muzzleFlashPrefab, gun.transform, MuzzleFlash.TipOf(gun, way, gun.transform.position), way);
        }

        if (weaponData == null)
        {
            return;
        }

        WeaponSounds.PlayShotAt(Weapon, weaponData.fireSound, shotStartPoint,
            weaponData.fireSoundVolume * GameSettings.Volume(SoundCategory.Weapons));

        StartCoroutine(RemoteBoltCycleSound());

        if (WeaponProfiles.IsShotgun(Weapon) && !FrontAmbience.Headless)
        {
            StartCoroutine(PumpSound());
        }

        StartCoroutine(EjectBrass());

        float travelTime = GetBulletTravelTime(Vector3.Distance(shotStartPoint, shotEndPoint));

        Tracer.Show(shotStartPoint, shotEndPoint, travelTime);
        BulletCrack.Pass(shotStartPoint, shotEndPoint, travelTime, FlameSide);
        ShowHoles(shotStartPoint, shotEndPoint);

        StartCoroutine(RemoteImpactAfterTravel(shotStartPoint, shotEndPoint, didHit, hitNormal, travelTime));
    }

    private IEnumerator RemoteImpactAfterTravel(Vector3 from, Vector3 point, bool didHit, Vector3 normal, float travelTime)
    {
        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
        }

        SoldierRagdoll.Shot(from, point, pelletsPerShot > 1 ? 1.6f : 1f);

        if (didHit)
        {
            SpawnBulletImpact(point, normal, null);
        }
    }

    private IEnumerator RemoteBoltCycleSound()
    {
        if (weaponData.boltCycleSound == null || fireMode != WeaponFireMode.BoltAction)
        {
            yield break;
        }

        yield return new WaitForSeconds(Mathf.Max(0f, BoltSoundDelay));

        AudioSource.PlayClipAtPoint(weaponData.boltCycleSound, transform.position + Vector3.up * 1.5f, weaponData.boltCycleSoundVolume * GameSettings.Volume(SoundCategory.Weapons));
    }

    // ---- Sight alignment tuning (editor helper) ----
    // Hold LEFT ALT while aiming: arrows move the weapon (up/down = height,
    // left/right = sideways), [ ] = closer/further, - = shrink, = = grow.
    // The on-screen readout shows the values to copy into the WeaponVisuals
    // asset (aim position + model scale).
    private bool aimTuningUsed;

    private void HandleAimPoseTuning()
    {
        if (!isAiming || fromTheHip || Keyboard.current == null || !Keyboard.current.leftAltKey.isPressed)
        {
            return;
        }

        float moveStep = 0.05f * Time.deltaTime;
        float scaleStep = 0.3f * Time.deltaTime;
        Vector3 delta = Vector3.zero;
        float scaleDelta = 0f;

        if (Keyboard.current.upArrowKey.isPressed) delta.y += moveStep;
        if (Keyboard.current.downArrowKey.isPressed) delta.y -= moveStep;
        if (Keyboard.current.rightArrowKey.isPressed) delta.x += moveStep;
        if (Keyboard.current.leftArrowKey.isPressed) delta.x -= moveStep;
        if (Keyboard.current.rightBracketKey.isPressed) delta.z += moveStep;
        if (Keyboard.current.leftBracketKey.isPressed) delta.z -= moveStep;
        if (Keyboard.current.equalsKey.isPressed) scaleDelta += scaleStep;
        if (Keyboard.current.minusKey.isPressed) scaleDelta -= scaleStep;

        if (delta == Vector3.zero && scaleDelta == 0f)
        {
            return;
        }

        aimTuningUsed = true;
        aimWeaponLocalPosition += delta;

        if (scaleDelta != 0f && weaponHolder != null)
        {
            Transform model = weaponHolder.Find("WeaponViewModel");

            if (model != null)
            {
                float scale = Mathf.Max(0.05f, model.localScale.x + scaleDelta);
                model.localScale = Vector3.one * scale;
            }
        }
    }

    private void OnGUI()
    {
        if (IsOwner && aimTuningUsed && Keyboard.current != null && Keyboard.current.leftAltKey.isPressed)
        {
            string scaleText = "";

            if (weaponHolder != null)
            {
                Transform model = weaponHolder.Find("WeaponViewModel");

                if (model != null)
                {
                    scaleText = "   Model Scale: " + model.localScale.x.ToString("0.00");
                }
            }

            GUI.Label(new Rect(10f, Screen.height - 60f, 900f, 25f),
                "AIM TUNE  Position: (" + aimWeaponLocalPosition.x.ToString("0.000") + ", "
                + aimWeaponLocalPosition.y.ToString("0.000") + ", "
                + aimWeaponLocalPosition.z.ToString("0.000") + ")" + scaleText
                + "   → copy into WeaponVisuals asset");
        }

        if (!IsOwner || !requiresDeploySetup)
        {
            return;
        }

        string message = null;

        if ((isAiming || braces) && !IsDeployed)
        {
            message = fromTheHip ? null : "DEPLOYING... " + Mathf.CeilToInt((deploySetupTime - deployTimer) * 10f) / 10f + "s";
        }
        else if ((isAiming || braces) && DeployBonusActive)
        {
            message = fromTheHip ? "STEADY" : "DEPLOYED";
        }

        if (message == null)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = new Color(1f, 0.9f, 0.5f);

        Matrix4x4 previousMatrix = GUI.matrix;
        GuiScale.Begin();
        GUI.Label(new Rect(0f, GuiScale.Height * 0.6f, GuiScale.Width, 28f), message, style);
        GUI.matrix = previousMatrix;
    }

    [ServerRpc]
    private void ServerReportReload()
    {
        serverReloadedSoFar = 0; // of the last one, should this one be turned down

        if (weaponData == null || !ShooterIsAlive || serverIsReloading || serverCurrentAmmo >= weaponData.clipSize || serverReserveAmmo <= 0)
        {
            return;
        }

        int shells = Mathf.Clamp(Mathf.Min(weaponData.clipSize - serverCurrentAmmo, serverReserveAmmo), 1, 255);
        float each = ReloadTime(serverCurrentAmmo, shells);
        serverReloadRoutine = StartCoroutine(ServerReload(each));
        ObserversPlayReloadSound((byte)shells, each);
    }

    // loaded: the shells he saw go in. The server is a moment ahead (ServerReload), so it may
    // have counted one more, or all of a clip: that goes back into his pouch.
    [ServerRpc]
    private void ServerReportReloadStopped(byte loaded)
    {
        if (serverIsReloading && serverReloadRoutine != null)
        {
            StopCoroutine(serverReloadRoutine);
        }

        serverIsReloading = false;
        int tooMany = Mathf.Min(serverReloadedSoFar - loaded, serverCurrentAmmo);
        serverReloadedSoFar = 0;

        if (tooMany > 0)
        {
            serverCurrentAmmo -= tooMany;
            serverReserveAmmo += tooMany;
        }
        else if (tooMany < 0)
        {
            TargetAmmoIs(Owner, serverCurrentAmmo, serverReserveAmmo);
        }

        ObserversReloadStopped();
    }

    [TargetRpc]
    private void TargetAmmoIs(NetworkConnection connection, int current, int reserve)
    {
        if (!isReloading)
        {
            currentAmmo = current;
            reserveAmmo = reserve;
        }
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversReloadStopped()
    {
        StopReloadSounds();
        SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

        if (soldier != null)
        {
            soldier.StopReload();
            SoldierTracks.NoteReloadStopped(GetComponent<PlayerNetworkSetup>());
        }
    }

    // The shooter's own reload began a trip over the network earlier and ends by
    // his clock: without the allowance that shots get, one fired the moment it
    // ends was often turned down.
    private IEnumerator ServerReload(float each)
    {
        serverIsReloading = true;
        serverReloadedSoFar = 0;
        float early = (float)TimeManager.TickDelta + ServerFireJitterAllowance;

        if (shellByShellReload)
        {
            while (serverCurrentAmmo < weaponData.clipSize && serverReserveAmmo > 0)
            {
                yield return new WaitForSeconds(Mathf.Max(0f, each - early));

                early = 0f;
                serverCurrentAmmo++;
                serverReserveAmmo--;
                serverReloadedSoFar++;
            }
        }
        else
        {
            yield return new WaitForSeconds(Mathf.Max(0f, each - early));

            int ammoNeeded = weaponData.clipSize - serverCurrentAmmo;
            int ammoToLoad = Mathf.Min(ammoNeeded, serverReserveAmmo);

            serverCurrentAmmo += ammoToLoad;
            serverReserveAmmo -= ammoToLoad;
            serverReloadedSoFar = ammoToLoad;
        }

        serverIsReloading = false;
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayReloadSound(byte shells, float each)
    {
        SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

        // The same reload the shooter sees (HeldActionRules).
        if (soldier != null && weaponData != null)
        {
            float seconds = HeldActionRules.ReloadSeconds(each, shells, shellByShellReload);
            int strokes = HeldActionRules.ReloadStrokes(shells, shellByShellReload);
            soldier.PlayReload(seconds, strokes, fireMode == WeaponFireMode.BoltAction);
            SoldierTracks.NoteReload(GetComponent<PlayerNetworkSetup>(), seconds, strokes, fireMode == WeaponFireMode.BoltAction);
        }

        if (weaponData == null || FrontAmbience.Headless)
        {
            return;
        }

        StopReloadSounds();
        reloadSounds = StartCoroutine(ReloadSounds(HeldActionRules.ReloadSeconds(each, shells, shellByShellReload), shells));
    }
}