using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

public class BoltActionRifle : NetworkBehaviour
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
    public bool keepWeaponLoweredDuringSprintLockout = true;
    public Vector3 normalWeaponLocalPosition;
    public Vector3 sprintWeaponLocalPosition = new Vector3(0.15f, -0.45f, 0.15f);
    public Vector3 normalWeaponLocalRotation;
    public Vector3 sprintWeaponLocalRotation = new Vector3(25f, -10f, 8f);
    public float weaponPoseMoveSpeed = 10f;

    // Incoming-fire state for this player; widens spread while suppressed.
    private PlayerSuppression suppression;

    [Tooltip("Scales how hard this weapon's near-misses suppress, on top of damage weighting.")]
    public float suppressionMultiplier = 1f;

    [Header("Aiming Down Sights")]
    public bool isAiming;
    // Latch for toggle-ADS gameplay option (see GameSettings.ToggleAds).
    private bool adsToggleState;
    public bool canAimDuringSprintLockout;
    public Vector3 aimWeaponLocalPosition = new Vector3(0f, -0.08f, 0.25f);
    public Vector3 aimWeaponLocalRotation = Vector3.zero;
    public float hipFieldOfView = 70f;
    public float aimFieldOfView = 45f;
    public float aimMoveSpeed = 12f;
    public float aimFovSpeed = 10f;

    private bool handlingDefaultsCaptured;
    private float defaultAimMoveSpeed;
    private float defaultAimFovSpeed;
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

    [Header("Debug Visuals")]
    public bool showShotLineInGame = true;
    public float shotLineDuration = 0.08f;
    public float shotLineWidth = 0.015f;
    public Color shotLineColor = Color.red;

    private int currentAmmo;
    private int reserveAmmo;
    private bool isCyclingBolt;
    private bool isReloading;
    private int rapidFireChainShotIndex;
    private float lastShotTime = -999f;
    private float rapidFireCurrentPenaltyPercent;

    // Server-authoritative mirror of ammo and fire timing, used to validate
    // client shot reports. Client-side fields above stay for responsiveness.
    private int serverCurrentAmmo;
    private int serverReserveAmmo;
    private bool serverIsReloading;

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

    private bool ShooterIsAlive => lifeHealth == null || lifeHealth.State == PlayerLifeState.Alive;

    private float deployTimer;

    public bool IsDeployed => !requiresDeploySetup || deployTimer >= deploySetupTime;

    // Deploy is an incentive, not a gate: the weapon always fires, but a
    // completed deploy shrinks spread and recoil to these fractions.
    public float deployedSpreadMultiplier = 0.35f;
    public float deployedRecoilMultiplier = 0.4f;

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
            defaultAimMoveSpeed = aimMoveSpeed;
            defaultAimFovSpeed = aimFovSpeed;
            defaultWeaponPoseMoveSpeed = weaponPoseMoveSpeed;

            if (weaponRecoil != null)
            {
                defaultRecoilPositionRecovery = weaponRecoil.positionRecoverySpeed;
                defaultRecoilRotationRecovery = weaponRecoil.rotationRecoverySpeed;
            }
        }

        aimMoveSpeed = profile.aimMoveSpeed > 0f ? profile.aimMoveSpeed : defaultAimMoveSpeed;
        aimFovSpeed = profile.aimFovSpeed > 0f ? profile.aimFovSpeed : defaultAimFovSpeed;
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
        weaponData.airborneInaccuracyPenalty = profile.airborneInaccuracyPenalty;
        weaponData.aimingInaccuracyMultiplier = profile.aimingInaccuracyMultiplier;
        weaponData.aimAccuracyBuildTime = profile.aimAccuracyBuildTime;
        weaponData.aimMoveSpeedMultiplier = profile.aimMoveSpeedMultiplier;
        weaponData.useRapidFireAccuracyPenalty = profile.useRapidFirePenalty;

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

            float inaccuracy = weaponData.baseInaccuracyAngle;

            if (playerController != null)
            {
                inaccuracy += weaponData.movingInaccuracyPenalty * AccuracyRules.MovingShare(playerController.IsMoving,
                    playerController.IsCrouching, GasMask.Local != null && GasMask.Local.Worn);

                if (!playerController.IsGrounded)
                {
                    inaccuracy += weaponData.airborneInaccuracyPenalty;
                }
            }

            float aimMultiplier = Mathf.Lerp(1f, weaponData.aimingInaccuracyMultiplier, aimAccuracy01);
            inaccuracy *= aimMultiplier;

            if (weaponData.useRapidFireAccuracyPenalty && rapidFireCurrentPenaltyPercent > 0f)
            {
                inaccuracy *= 1f + rapidFireCurrentPenaltyPercent;
            }

            if (DeployBonusActive)
            {
                inaccuracy *= deployedSpreadMultiplier;
            }

            // Being shot at makes you shoot worse. Added rather than scaled
            // so it still bites a fully-settled ADS shot.
            if (suppression != null)
            {
                inaccuracy += suppression.InaccuracyPenalty;
            }

            return inaccuracy;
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

        suppression = GetComponentInParent<PlayerSuppression>();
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
        adsToggleState = false;

        if (playerCamera != null)
        {
            playerCamera.fieldOfView = HipFieldOfView;
        }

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
            return;
        }

        UpdateRapidFirePenaltyReset();
        UpdateAiming();
        HandleAimPoseTuning();
        UpdateWeaponSprintPose();

        // LMG setup: deploying means holding aim in place for the setup time.
        if (requiresDeploySetup)
        {
            bool movingBreaksDeploy = playerController != null && playerController.IsMoving;
            deployTimer = isAiming && !movingBreaksDeploy ? deployTimer + Time.deltaTime : 0f;
        }

        if (Mouse.current == null || Keyboard.current == null || weaponData == null)
        {
            return;
        }

        if (PauseMenu.IsOpen || FortificationBuilder.MenuOpen || ChatBox.BlocksInput || SpawnSwoop.IsPlaying || GasMask.HandsBusy)
        {
            return;
        }

        bool firePressed = fireMode == WeaponFireMode.Automatic
            ? Mouse.current.leftButton.isPressed
            : Mouse.current.leftButton.wasPressedThisFrame;

        if (firePressed)
        {
            TryFire();
        }

        if (GameSettings.Pressed(GameAction.Reload))
        {
            TryReload();
        }
    }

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
            UpdateCameraFov(false);
            ApplyAimMoveSpeedPenalty(false);
            return;
        }

        bool aimInputActive;

        if (GameSettings.ToggleAds)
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

        isAiming = aimInputActive && !blockedBySprint && !isReloading && !GasMask.HandsBusy
            && !PauseMenu.IsOpen && !FortificationBuilder.MenuOpen;

        // Keep the toggle latch in sync when aiming is force-broken, so the
        // next right-click always turns ADS on rather than off.
        if (!isAiming)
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

        UpdateCameraFov(isAiming);
        ApplyAimMoveSpeedPenalty(isAiming);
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

        float targetFov = aiming ? aimFieldOfView : HipFieldOfView;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.deltaTime * aimFovSpeed);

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

        bool shouldLowerWeapon = forceSprintPoseForTesting;

        if (playerController != null)
        {
            if (playerController.IsSprinting)
            {
                shouldLowerWeapon = true;
            }
            else if (keepWeaponLoweredDuringSprintLockout && IsSprintFireLocked && !isAiming)
            {
                shouldLowerWeapon = true;
            }
        }

        Vector3 basePosition;
        Vector3 baseRotation;

        if (shouldLowerWeapon)
        {
            basePosition = sprintWeaponLocalPosition;
            baseRotation = sprintWeaponLocalRotation;
        }
        else if (isAiming)
        {
            basePosition = aimWeaponLocalPosition;
            baseRotation = aimWeaponLocalRotation;
        }
        else
        {
            basePosition = normalWeaponLocalPosition;
            baseRotation = normalWeaponLocalRotation;
        }

        Vector3 recoilPositionOffset = weaponRecoil != null ? weaponRecoil.PositionOffset : Vector3.zero;
        Vector3 recoilRotationOffset = weaponRecoil != null ? weaponRecoil.RotationOffset : Vector3.zero;

        Vector3 targetPosition = basePosition + recoilPositionOffset;
        Quaternion targetRotation = Quaternion.Euler(baseRotation + recoilRotationOffset);

        float moveSpeed = isAiming ? aimMoveSpeed : weaponPoseMoveSpeed;

        weaponHolder.localPosition = Vector3.Lerp(weaponHolder.localPosition, targetPosition, Time.deltaTime * moveSpeed);
        weaponHolder.localRotation = Quaternion.Slerp(weaponHolder.localRotation, targetRotation, Time.deltaTime * moveSpeed);
    }

    private void TryFire()
    {
        if (isReloading)
        {
            Debug.Log("Cannot fire while reloading.");
            return;
        }

        if (isCyclingBolt)
        {
            Debug.Log("Cycling bolt.");
            return;
        }

        if (!CanFireAfterSprint())
        {
            Debug.Log("Cannot fire while sprinting or recovering from sprint.");
            return;
        }

        if (currentAmmo <= 0)
        {
            Debug.Log("Empty. Press R to reload.");
            return;
        }

        Fire();
        currentAmmo--;

        Debug.Log("Ammo: " + currentAmmo + "/" + reserveAmmo);

        StartCoroutine(CycleBolt());

        FirstPersonView firstPerson = GetComponent<FirstPersonView>();

        if (firstPerson != null && fireMode == WeaponFireMode.BoltAction)
        {
            firstPerson.PlayBolt(weaponData.boltCycleTime);
        }
        else if (firstPerson != null)
        {
            firstPerson.PlayPump();
        }
    }

    private bool CanFireAfterSprint()
    {
        return !IsSprintFireLocked;
    }

    private void Fire()
    {
        UpdateRapidFirePenaltyForShot();

        // Capture the aim ray from the camera's orientation at the moment of
        // the trigger pull, before recoil kicks the camera for the NEXT shot.
        Ray ray = GetShotRay();

        PlayFireSound();
        SpawnMuzzleFlash();
        NoteShot();
        StartCoroutine(EjectBrass());

        if (TryGetComponent(out FirstPersonView view))
        {
            view.PlayShot();
        }

        if (weaponRecoil != null)
        {
            float recoilMultiplier = weaponRecoil.GetRecoilMultiplier(isAiming);

            if (DeployBonusActive)
            {
                recoilMultiplier *= deployedRecoilMultiplier;
            }

            weaponRecoil.ApplyRecoil(recoilMultiplier);
        }

        if (pelletsPerShot > 1)
        {
            FirePellets(ray);
            return;
        }

        bool didHit = SoldierHitboxes.Raycast(ray, out RaycastHit hit, weaponData.range, out float limbShare);

        Vector3 shotStartPoint = muzzlePoint != null ? muzzlePoint.position : ray.origin;
        Vector3 shotEndPoint = didHit ? hit.point : ray.origin + ray.direction * weaponData.range;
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
                GetHitboxInfo(hit.collider, limbShare, out float damageMultiplier, out bool isHeadshot);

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

        ServerReportFire(ray.origin, shotStartPoint, shotEndPoint, didHit, hitNormal, targetObject,
            garrisonPost >= 0 ? 0f : bodyMultiplier, garrisonPost >= 0 ? (byte)0 : headHits,
            structureId, (byte)(structureId >= 0 ? 1 : 0), shotEndPoint);

        if (garrisonPost >= 0)
        {
            ServerReportGarrisonHit(ray.origin, shotEndPoint, garrisonPost, bodyMultiplier, headHits);
        }

        StartCoroutine(ResolveShotAfterTravel(ray, didHit, hit, shotStartPoint, shotEndPoint, targetObject));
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

        for (int pellet = 0; pellet < pelletsPerShot; pellet++)
        {
            float spreadAngle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(0f, spreadRadius);

            Vector3 pelletDirection = aimRay.direction;
            pelletDirection += playerCamera.transform.right * Mathf.Cos(spreadAngle) * radius;
            pelletDirection += playerCamera.transform.up * Mathf.Sin(spreadAngle) * radius;

            Ray ray = new Ray(aimRay.origin, pelletDirection.normalized);
            bool didHit = SoldierHitboxes.Raycast(ray, out RaycastHit hit, weaponData.range, out float limbShare);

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
                    GetHitboxInfo(hit.collider, limbShare, out float pelletMultiplier, out bool pelletHeadshot);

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
                    GetHitboxInfo(hit.collider, limbShare, out float garrisonMultiplier, out bool garrisonHeadshot);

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
                reportStructureId, structurePellets, reportStructurePoint);
        }
        else
        {
            // No networked victim: still report so the server spends the shell
            // and observers get the fire effects.
            Ray centerRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            ServerReportFire(aimRay.origin, shotStartPoint, shotStartPoint + centerRay.direction * weaponData.range, false, Vector3.zero, null,
                0f, 0, reportStructureId, structurePellets, reportStructurePoint);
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

    private IEnumerator ResolveShotAfterTravel(Ray ray, bool didHit, RaycastHit hit, Vector3 shotStartPoint, Vector3 shotEndPoint, NetworkObject targetObject)
    {
        float travelDistance = didHit ? Vector3.Distance(shotStartPoint, shotEndPoint) : weaponData.range;
        float travelTime = GetBulletTravelTime(travelDistance);

        if (showShotLineInGame && muzzlePoint != null)
        {
            StartCoroutine(ShowTravelLine(shotStartPoint, shotEndPoint, travelTime));
        }

        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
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
            yield break;
        }

        // Player-built structures: damage was reported with the shot itself
        // and is computed and applied by the server. Garrison soldiers too
        // (ServerReportGarrisonHit).
        if (hit.collider.GetComponentInParent<FortificationStructure>() != null
            || hit.collider.GetComponentInParent<GarrisonBody>() != null)
        {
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

            GetHitboxInfo(hit.collider, 0f, out float damageMultiplier, out bool isHeadshot);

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

    // One for every tracer: a new one each shot was never freed.
    private static Material tracerMaterial;

    private IEnumerator ShowTravelLine(Vector3 startPoint, Vector3 endPoint, float travelTime)
    {
        GameObject lineObject = new GameObject("BulletTravelLine") { layer = KillPhotos.NotInPhotos };
        LineRenderer lineRenderer = lineObject.AddComponent<LineRenderer>();

        // Scheduled with the engine so the line can never outlive its timer,
        // even if this coroutine is interrupted before reaching Destroy below.
        Destroy(lineObject, Mathf.Max(0f, travelTime) + shotLineDuration + 0.1f);

        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = shotLineWidth;
        lineRenderer.endWidth = shotLineWidth;
        lineRenderer.startColor = shotLineColor;
        lineRenderer.endColor = shotLineColor;
        lineRenderer.sharedMaterial = tracerMaterial != null ? tracerMaterial : tracerMaterial = new Material(Shader.Find("Sprites/Default"));

        if (travelTime <= 0f)
        {
            lineRenderer.SetPosition(0, startPoint);
            lineRenderer.SetPosition(1, endPoint);

            yield return new WaitForSeconds(shotLineDuration);

            Destroy(lineObject);
            yield break;
        }

        float timer = 0f;

        while (timer < travelTime)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(timer / travelTime);
            Vector3 currentEndPoint = Vector3.Lerp(startPoint, endPoint, progress);

            lineRenderer.SetPosition(0, startPoint);
            lineRenderer.SetPosition(1, currentEndPoint);

            yield return null;

            // After a long hitch its own timer has taken it away already.
            if (lineRenderer == null)
            {
                yield break;
            }
        }

        lineRenderer.SetPosition(0, startPoint);
        lineRenderer.SetPosition(1, endPoint);

        yield return new WaitForSeconds(shotLineDuration);

        Destroy(lineObject);
    }

    private bool IsHeadshot(Collider hitCollider)
    {
        string colliderName = hitCollider.name.ToLower();

        return colliderName.Contains("head");
    }

    private Ray GetShotRay()
    {
        Ray centerRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        float inaccuracyAngle = CurrentInaccuracyAngle;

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
        }

        fireSource.pitch = pitch;
        fireSource.PlayOneShot(shot, weaponData.fireSoundVolume * volume * GameSettings.Volume(SoundCategory.Weapons));
    }

    private void PlayReloadSound()
    {
        if (weaponData.reloadSound == null || audioSource == null)
        {
            return;
        }

        audioSource.PlayOneShot(weaponData.reloadSound, weaponData.reloadSoundVolume * GameSettings.Volume(SoundCategory.Weapons));
    }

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
        else if (Weapon == WeaponId.Shotgun)
        {
            yield return new WaitForSeconds(HeldActionRules.PumpDelay + HeldActionRules.PumpSeconds * HeldActionRules.PumpOpen);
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

        MuzzleFlash.Show(muzzleFlashPrefab, muzzlePoint, muzzlePoint.position, muzzlePoint.forward);
    }

    // Dirt, wood, stone, metal, sandbags or a man: ImpactEffects tells. The
    // other players only get the point, and look up what is there; nothing
    // there any more means the man who was hit has moved on.
    private void SpawnBulletImpact(Vector3 point, Vector3 normal, Collider struck)
    {
        ImpactEffects.Play(point, normal, struck, ImpactSurface.Flesh, bulletImpactPrefab, bulletImpactLifetime);
    }

    private IEnumerator CycleBolt()
    {
        isCyclingBolt = true;

        float delay = Mathf.Clamp(weaponData.boltCycleSoundDelay, 0f, weaponData.boltCycleTime);

        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        // Semi-auto and automatic weapons reuse this coroutine purely as the
        // fire interval; only real bolt actions get the bolt sound.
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

        int shells = Mathf.Min(weaponData.clipSize - currentAmmo, reserveAmmo);
        StartCoroutine(Reload());
        ServerReportReload();

        FirstPersonView firstPerson = GetComponent<FirstPersonView>();

        if (firstPerson != null)
        {
            firstPerson.PlayReload(HeldActionRules.ReloadSeconds(weaponData.reloadTime, shells, shellByShellReload),
                HeldActionRules.ReloadStrokes(shells, shellByShellReload), fireMode == WeaponFireMode.BoltAction);
        }
    }

    private IEnumerator Reload()
    {
        isReloading = true;
        Debug.Log("Reloading...");

        PlayReloadSound();

        if (shellByShellReload)
        {
            // Tube-fed: one shell per reloadTime until full or dry.
            while (currentAmmo < weaponData.clipSize && reserveAmmo > 0)
            {
                yield return new WaitForSeconds(weaponData.reloadTime);

                currentAmmo++;
                reserveAmmo--;
            }
        }
        else
        {
            yield return new WaitForSeconds(weaponData.reloadTime);

            int ammoNeeded = weaponData.clipSize - currentAmmo;
            int ammoToLoad = Mathf.Min(ammoNeeded, reserveAmmo);

            currentAmmo += ammoToLoad;
            reserveAmmo -= ammoToLoad;
        }

        isReloading = false;

        Debug.Log("Reloaded. Ammo: " + currentAmmo + "/" + reserveAmmo);
    }

    // limbShare: from SoldierHitboxes.Raycast, over 0 when it is an arm, a leg or his side.
    private void GetHitboxInfo(Collider hitCollider, float limbShare, out float damageMultiplier, out bool isHeadshot)
    {
        // Bots score no headshots.
        if (limbShare > 0f || BotClient.Running)
        {
            damageMultiplier = limbShare > 0f ? limbShare : 1f;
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
    }

    // aimOrigin is the camera ray origin the client raycast from; it drives
    // validation, falloff, and travel time. shotStartPoint is the muzzle and
    // is only used for visuals. Damage is computed here from per-pellet head
    // hit counts and summed body multipliers — the client never sends a
    // damage figure.
    [ServerRpc]
    private void ServerReportFire(Vector3 aimOrigin, Vector3 shotStartPoint, Vector3 shotEndPoint, bool didHit, Vector3 hitNormal,
        NetworkObject targetObject, float bodyMultiplier, byte headHits, int structureId, byte structurePellets, Vector3 structureHitPoint)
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

        if (serverIsReloading || serverCurrentAmmo <= 0)
        {
            Debug.Log("[Rifle Server] Shot rejected: reloading or out of ammo (" + serverCurrentAmmo + ").");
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

        if (didHit && shotDistance > weaponData.range * ServerRangeTolerance)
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

        serverCurrentAmmo--;
        serverNextShotDueTime = Mathf.Max(serverNextShotDueTime, Time.time - jitterSlack) + weaponData.boltCycleTime;
        serverGarrisonHitAllowed = true;

        ObserversPlayFireEffects(shotStartPoint, shotEndPoint, didHit, hitNormal);

        // Rounds cracking past an enemy suppress them, hit or miss — a hit
        // just counts for more.
        PlayerSuppression.ServerApplyShotSuppression(this, shotStartPoint, shotEndPoint,
            shooterTeam != null ? shooterTeam.team : Team.Neutral, OwnerId,
            didHit ? targetObject : null);

        if (structureId >= 0 && structurePellets > 0)
        {
            ServerTryStructureHit(aimOrigin, structureId, structurePellets, structureHitPoint);
        }

        if (!didHit || targetObject == null || targetObject == NetworkObject)
        {
            return;
        }

        if (!ServerHitIsNearTarget(targetObject, shotEndPoint))
        {
            return;
        }

        if (!ServerValidation.HasLineOfSight(aimOrigin, shotEndPoint))
        {
            Debug.Log("[Rifle Server] Hit rejected: no line of sight to the impact.");
            return;
        }

        int pellets = Mathf.Max(1, pelletsPerShot);
        int clampedHeadHits = Mathf.Min(headHits, pellets);
        float clampedBodyMultiplier = Mathf.Clamp(bodyMultiplier, 0f, (pellets - clampedHeadHits) * ServerMaxBodyMultiplier);

        if (clampedHeadHits == 0 && clampedBodyMultiplier <= 0f)
        {
            return;
        }

        StartCoroutine(ServerApplyHitAfterTravel(Owner, targetObject, aimOrigin, shotEndPoint, shotDistance, clampedBodyMultiplier, clampedHeadHits));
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

    private void ServerTryStructureHit(Vector3 aimOrigin, int structureId, int pellets, Vector3 hitPoint)
    {
        if (FortificationManager.Instance == null)
        {
            return;
        }

        float distance = Vector3.Distance(aimOrigin, hitPoint);

        if (distance > weaponData.range * ServerRangeTolerance
            || !FortificationManager.Instance.ServerIsPointNearStructure(structureId, hitPoint)
            || !ServerValidation.HasLineOfSight(aimOrigin, hitPoint))
        {
            Debug.Log("[Rifle Server] Structure hit rejected.");
            return;
        }

        int pelletCount = Mathf.Min(pellets, Mathf.Max(1, pelletsPerShot));
        float damage = GetBaseDamageAtDistance(distance, false) * pelletCount;

        StartCoroutine(ServerApplyStructureHitAfterTravel(structureId, damage, distance));
    }

    private IEnumerator ServerApplyStructureHitAfterTravel(int structureId, float damage, float distance)
    {
        float travelTime = GetBulletTravelTime(distance);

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

        FortificationManager.Instance.ServerDamageStructureDirect(structureId, damage, DamageType.Bullet, team, setup);
    }

    // How this weapon throws the man it kills.
    private RagdollCause PushOf(bool headshot)
    {
        return headshot ? RagdollCause.Headshot : pelletsPerShot > 1 ? RagdollCause.Buckshot : RagdollCause.Bullet;
    }

    private IEnumerator ServerApplyHitAfterTravel(NetworkConnection shooter, NetworkObject targetObject, Vector3 shotOrigin, Vector3 impactPoint, float shotDistance, float bodyMultiplier, int headHits)
    {
        float travelTime = GetBulletTravelTime(shotDistance);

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
        float finalDamage = GetBaseDamageAtDistance(shotDistance, false) * bodyMultiplier
            + GetBaseDamageAtDistance(shotDistance, true) * headshotDamageMultiplier * headHits;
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
            playerHealth.ServerNotePush(SoldierRagdoll.PushFor(PushOf(isHeadshot), impactPoint - shotOrigin), isHeadshot);
            killedTarget = playerHealth.ServerTakeDamage(finalDamage, shotOrigin, GetComponent<PlayerNetworkSetup>(), weaponName);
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
    private bool serverGarrisonHitAllowed;

    [ServerRpc]
    private void ServerReportGarrisonHit(Vector3 aimOrigin, Vector3 impact, int post, float bodyMultiplier, byte headHits)
    {
        if (!serverGarrisonHitAllowed || weaponData == null)
        {
            return;
        }

        serverGarrisonHitAllowed = false;
        GarrisonManager garrison = GarrisonManager.Instance;

        if (garrison == null || !ServerValidation.IsFinite(aimOrigin) || !ServerValidation.IsFinite(impact)
            || !ServerValidation.IsFinite(bodyMultiplier))
        {
            return;
        }

        Vector3 approximateEyePosition = transform.position + Vector3.up * ApproximateEyeHeight;
        float shotDistance = Vector3.Distance(aimOrigin, impact);

        if (Vector3.Distance(approximateEyePosition, aimOrigin) > ServerShotOriginTolerance
            || shotDistance > weaponData.range * ServerRangeTolerance)
        {
            return;
        }

        if (!garrison.ServerIsHitNearPost(post, impact))
        {
            Debug.Log("[Rifle Server] Garrison hit rejected: impact is not on the soldier.");
            return;
        }

        if (!ServerValidation.HasLineOfSight(aimOrigin, impact))
        {
            Debug.Log("[Rifle Server] Garrison hit rejected: no line of sight to the impact.");
            return;
        }

        int pellets = Mathf.Max(1, pelletsPerShot);
        int clampedHeadHits = Mathf.Min(headHits, pellets);
        float clampedBodyMultiplier = Mathf.Clamp(bodyMultiplier, 0f, (pellets - clampedHeadHits) * ServerMaxBodyMultiplier);

        if (clampedHeadHits == 0 && clampedBodyMultiplier <= 0f)
        {
            return;
        }

        StartCoroutine(ServerApplyGarrisonHitAfterTravel(Owner, post, shotDistance, clampedBodyMultiplier, clampedHeadHits));
    }

    private IEnumerator ServerApplyGarrisonHitAfterTravel(NetworkConnection shooter, int post, float shotDistance, float bodyMultiplier, int headHits)
    {
        float travelTime = GetBulletTravelTime(shotDistance);

        if (travelTime > 0f)
        {
            yield return new WaitForSeconds(travelTime);
        }

        GarrisonManager garrison = GarrisonManager.Instance;

        if (garrison == null)
        {
            yield break;
        }

        float finalDamage = GetBaseDamageAtDistance(shotDistance, false) * bodyMultiplier
            + GetBaseDamageAtDistance(shotDistance, true) * headshotDamageMultiplier * headHits;
        PlayerNetworkSetup setup = GetComponent<PlayerNetworkSetup>();
        Team team = setup != null ? setup.AssignedTeam : (shooterTeam != null ? shooterTeam.team : Team.Neutral);

        // Own side's garrison takes nothing (and shows no marker).
        Vector3 push = SoldierRagdoll.PushFor(PushOf(headHits > 0), garrison.PostPosition(post) - transform.position);

        if (!garrison.ServerDamagePost(post, finalDamage, team, out bool killed, push, headHits > 0))
        {
            yield break;
        }

        if (killed && headHits > 0)
        {
            garrison.ServerPopHelmet(post, transform.position);
        }

        if (shooter != null && shooter.IsActive)
        {
            TargetHitConfirmed(shooter, finalDamage, killed, headHits > 0);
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
    private void ObserversPlayFireEffects(Vector3 shotStartPoint, Vector3 shotEndPoint, bool didHit, Vector3 hitNormal)
    {
        SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

        if (soldier != null)
        {
            soldier.PlayFire(fireMode == WeaponFireMode.BoltAction, weaponData != null ? weaponData.boltCycleTime : 1f);
        }

        NoteShot();
        GameObject gun = soldier != null ? soldier.HeldInstance(soldier.HeldSlot) : null;

        if (gun != null && gun.activeInHierarchy)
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
        StartCoroutine(EjectBrass());

        float travelTime = GetBulletTravelTime(Vector3.Distance(shotStartPoint, shotEndPoint));

        if (showShotLineInGame)
        {
            StartCoroutine(ShowTravelLine(shotStartPoint, shotEndPoint, travelTime));
        }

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

        yield return new WaitForSeconds(Mathf.Max(0f, weaponData.boltCycleSoundDelay));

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
        if (!isAiming || Keyboard.current == null || !Keyboard.current.leftAltKey.isPressed)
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

        if (isAiming && !IsDeployed)
        {
            message = "DEPLOYING... " + Mathf.CeilToInt((deploySetupTime - deployTimer) * 10f) / 10f + "s";
        }
        else if (isAiming && DeployBonusActive)
        {
            message = "DEPLOYED";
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
        if (weaponData == null || !ShooterIsAlive || serverIsReloading || serverCurrentAmmo >= weaponData.clipSize || serverReserveAmmo <= 0)
        {
            return;
        }

        int shells = Mathf.Clamp(Mathf.Min(weaponData.clipSize - serverCurrentAmmo, serverReserveAmmo), 1, 255);
        StartCoroutine(ServerReload());
        ObserversPlayReloadSound((byte)shells);
    }

    // The shooter's own reload began a trip over the network earlier and ends by
    // his clock: without the allowance that shots get, one fired the moment it
    // ends was often turned down.
    private IEnumerator ServerReload()
    {
        serverIsReloading = true;
        float early = (float)TimeManager.TickDelta + ServerFireJitterAllowance;

        if (shellByShellReload)
        {
            while (serverCurrentAmmo < weaponData.clipSize && serverReserveAmmo > 0)
            {
                yield return new WaitForSeconds(Mathf.Max(0f, weaponData.reloadTime - early));

                early = 0f;
                serverCurrentAmmo++;
                serverReserveAmmo--;
            }
        }
        else
        {
            yield return new WaitForSeconds(Mathf.Max(0f, weaponData.reloadTime - early));

            int ammoNeeded = weaponData.clipSize - serverCurrentAmmo;
            int ammoToLoad = Mathf.Min(ammoNeeded, serverReserveAmmo);

            serverCurrentAmmo += ammoToLoad;
            serverReserveAmmo -= ammoToLoad;
        }

        serverIsReloading = false;
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayReloadSound(byte shells)
    {
        SoldierAnimationDriver soldier = GetComponentInChildren<SoldierAnimationDriver>();

        // The same reload the shooter sees (HeldActionRules).
        if (soldier != null && weaponData != null)
        {
            float seconds = HeldActionRules.ReloadSeconds(weaponData.reloadTime, shells, shellByShellReload);
            int strokes = HeldActionRules.ReloadStrokes(shells, shellByShellReload);
            soldier.PlayReload(seconds, strokes, fireMode == WeaponFireMode.BoltAction);
            SoldierTracks.NoteReload(GetComponent<PlayerNetworkSetup>(), seconds, strokes, fireMode == WeaponFireMode.BoltAction);
        }

        if (weaponData == null || weaponData.reloadSound == null)
        {
            return;
        }

        AudioSource.PlayClipAtPoint(weaponData.reloadSound, transform.position + Vector3.up * 1.5f, weaponData.reloadSoundVolume * GameSettings.Volume(SoundCategory.Weapons));
    }
}