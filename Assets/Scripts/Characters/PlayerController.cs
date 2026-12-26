using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

// Client-authoritative movement (the owner moves its own CharacterController
// every frame and the NetworkTransform replicates it), with a server-side
// plausibility check that rubber-bands speed, teleport, and fly hacks.
// Full prediction/reconciliation is deferred to networking Phase 5.
[RequireComponent(typeof(CharacterController))]
public partial class PlayerController : NetworkBehaviour
{
    [Header("References")]
    public Camera playerCamera;

    [Header("Movement")]
    public float walkSpeed = 3.5f;
    public float sprintSpeed = 6f;
    public float jumpHeight = 0.77f;
    public float gravity = -20f;

    [Range(0f, 1f)]
    [Tooltip("Horizontal move speed multiplier while airborne.")]
    public float airControlMultiplier = 0.75f;

    [Header("Crouch")]
    [Range(0.3f, 0.9f)]
    public float crouchHeightMultiplier = 0.75f;
    [Range(0.1f, 1f)]
    public float crouchSpeedMultiplier = 0.7143f; // 2.5 m/s
    public float crouchCameraLerpSpeed = 10f;

    [Header("Weapon Movement")]
    public float weaponMoveSpeedMultiplier = 1f;

    [Header("Look")]
    public float mouseSensitivity = 0.12f;
    public float minPitch = -80f;
    public float maxPitch = 80f;

    [Header("Server Movement Check")]
    [Tooltip("Slack on top of the fastest legitimate ground speed before the server corrects a player.")]
    public float serverSpeedTolerance = 1.35f;

    [Tooltip("Seconds of movement the server lets a player bank, so a lag spike that delivers queued moves at once is not flagged.")]
    public float serverMoveBurstSeconds = 1f;

    [Tooltip("Height above the last ground contact a player may rise (beyond the jump height) before it counts as flying.")]
    public float serverAscentSlack = 1.25f;

    [Tooltip("Failed movement checks in a row (each 0.75 s apart, each answered with a correction) before the server kicks " +
        "the client. A legit client obeys the first correction and passes the next check; a modified client that keeps " +
        "its illegal position never does. 0 disables kicking.")]
    public int serverKickAfterIgnoredCorrections = 4;

    private CharacterController characterController;
    private Vector3 verticalVelocity;
    private float environmentSlowMultiplier = 1f;
    private float environmentSlowUntil;
    private Vector2 currentMoveInput;
    private float pitch;
    private bool isMoving;
    private bool isSprinting;
    private float lastSprintEndTime = -999f;

    private bool isCrouching;
    private float standHeight;
    private Vector3 standCenter;
    private float standCameraLocalY;
    private bool crouchCached;

    public bool IsCrouching => isCrouching;

    // Camera pitch in degrees, positive looking down.
    public float Pitch => pitch;

    public bool IsMoving => isMoving;
    public bool IsSprinting => isSprinting;
    public bool IsGrounded => characterController != null && characterController.isGrounded;
    public float LastSprintEndTime => lastSprintEndTime;
    public Vector2 CurrentMoveInput => currentMoveInput;
    private bool sprintToggled;
    private PlayerSuppression suppression;

    [Header("Debug")]
    [Tooltip("F9 toggles a speedometer overlay for testing movement tuning.")]
    public bool speedometerEnabled;
    private float lastHorizontalSpeed;

    // How he goes over the ground now, metres a second: it takes him a moment to set off, stop and
    // turn round (MoveRules.Push).
    private Vector3 pace;

    public bool SprintInputHeld => GameSettings.ToggleSprint ? sprintToggled : GameSettings.Held(GameAction.Sprint);

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        characterController = GetComponent<CharacterController>();

        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>();
        }
    }

    // The movement check runs on the network tick rather than Update: remote
    // players' controllers are disabled on every non-owner (including the
    // server), and TimeManager events fire regardless of enabled state.
    public override void OnStartServer()
    {
        base.OnStartServer();

        ServerHistory = new PositionHistory(PositionHistory.CapacityFor(1.5, TimeManager.TickDelta));
        ServerResetMovementBaseline();
        TimeManager.OnTick += ServerOnTick;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        if (TimeManager != null)
        {
            TimeManager.OnTick -= ServerOnTick;
        }
    }

    private void ServerOnTick()
    {
        Vector3 position = transform.position;
        ServerHistory?.Add(Time.timeAsDouble, position.x, position.y, position.z);

        // The host's own player is not checked: the host is the authority.
        if (!IsOwner)
        {
            ServerValidateMovement((float)TimeManager.TickDelta);
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (IsOwner)
        {
            LockCursor();
        }
    }

    private void Update()
    {
        if (!IsOwner)
        {
            return;
        }

        if (Keyboard.current == null || Mouse.current == null)
        {
            return;
        }

        // Pause and build menus own the cursor and look while open; movement
        // continues (the game does not stop in multiplayer). Without this the
        // cursor re-locks the instant you click a build tile.
        if (!PauseMenu.IsOpen && !FortificationBuilder.MenuOpen)
        {
            HandleLook();

            // Esc while typing only closes the chat line.
            if (!ChatBox.BlocksInput)
            {
                HandleCursor();
            }
        }

        HandleMovement();
        MoveHead();

        if (Keyboard.current.f9Key.wasPressedThisFrame && !ChatBox.BlocksInput)
        {
            speedometerEnabled = !speedometerEnabled;
        }
    }

    // Testing overlay: horizontal speed (what walk/sprint/duckboard/air
    // tuning actually changes), vertical speed, and ground state.
    private void OnGUI()
    {
        if (!IsOwner || !speedometerEnabled)
        {
            return;
        }

        GuiScale.Begin();

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft
        };
        style.normal.textColor = Color.white;

        string text = lastHorizontalSpeed.ToString("0.00") + " m/s"
            + "\nvert " + verticalVelocity.y.ToString("0.00") + " m/s"
            + "\n" + (IsGrounded ? "grounded" : "airborne");

        GUI.Label(new Rect(16f, 16f, 260f, 90f), text, style);
    }

    private void HandleLook()
    {
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();

        float lookSpeed = LookSpeed;

        // At his mortar he looks about without turning it, and goes round behind it as he does.
        if (MortarCrew.Busy)
        {
            MortarCrew.Local.Look(mouseDelta * lookSpeed);
            transform.rotation = MortarCrew.Local.Facing(transform.rotation);
            pitch = Mathf.MoveTowards(pitch, MortarCrew.LooksDown, 90f * Time.deltaTime);
            AimCamera();
            return;
        }

        float turn = mouseDelta.x * lookSpeed;
        transform.Rotate(Vector3.up * (BayonetCharge.Busy ? ChargeRules.Turn(turn, Time.deltaTime) : turn));

        pitch -= mouseDelta.y * lookSpeed;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        AimCamera();
    }

    private void HandleMovement()
    {
        bool grounded = characterController.isGrounded;

        if (grounded && verticalVelocity.y < 0f)
        {
            verticalVelocity.y = -2f;
        }

        Vector2 moveInput = Vector2.zero;

        if (GameSettings.Held(GameAction.MoveForward)) moveInput.y += 1f;
        if (GameSettings.Held(GameAction.MoveBackward)) moveInput.y -= 1f;
        if (GameSettings.Held(GameAction.MoveRight)) moveInput.x += 1f;
        if (GameSettings.Held(GameAction.MoveLeft)) moveInput.x -= 1f;

        // A bayonet charge runs by itself; with the blade in his man he stands.
        BayonetCharge charge = BayonetCharge.Local;
        bool charging = charge != null && charge.Charging, rooted = charge != null && charge.Rooted;
        bool serving = MortarCrew.Busy;
        rooted |= serving;

        if (charging || rooted)
        {
            moveInput = rooted ? Vector2.zero : new Vector2(moveInput.x * ChargeRules.SideShare, 1f);
        }

        moveInput = Vector2.ClampMagnitude(moveInput, 1f);

        currentMoveInput = moveInput;
        isMoving = currentMoveInput.sqrMagnitude > 0.01f;

        HandleCrouch(grounded);

        // Nobody runs sideways or backwards (the user): forward, or forward and aside.
        bool goesForward = currentMoveInput.y > 0.01f;
        bool wasSprinting = isSprinting;
        bool sprintInputHeld;

        if (GameSettings.ToggleSprint)
        {
            // Tap to latch sprint; it drops when you stop going forward or crouch.
            if (GameSettings.Pressed(GameAction.Sprint))
            {
                sprintToggled = !sprintToggled;
            }

            if (!goesForward || isCrouching)
            {
                sprintToggled = false;
            }

            sprintInputHeld = sprintToggled;
        }
        else
        {
            sprintToggled = false;
            sprintInputHeld = GameSettings.Held(GameAction.Sprint);
        }

        isSprinting = (charging || sprintInputHeld && (charge == null || !charge.Winded)) && goesForward && !isCrouching;

        if (wasSprinting && !isSprinting)
        {
            lastSprintEndTime = Time.time;
        }

        float currentSpeed = isSprinting ? sprintSpeed : walkSpeed;
        currentSpeed *= Mathf.Max(0f, weaponMoveSpeedMultiplier);

        if (isCrouching)
        {
            currentSpeed *= crouchSpeedMultiplier;
        }

        // Environmental slow (barbed wire). Re-applied every frame the player
        // stays inside a zone; expires on its own shortly after leaving.
        if (Time.time < environmentSlowUntil)
        {
            currentSpeed *= environmentSlowMultiplier;
        }

        if (Time.time < environmentBoostUntil)
        {
            currentSpeed *= environmentBoostMultiplier;
        }

        if (charging)
        {
            currentSpeed *= ChargeRules.SpeedFactor;
        }

        // The whistle, morphine.
        if (boosts != null || TryGetComponent(out boosts))
        {
            currentSpeed *= boosts.SpeedBoost;
        }

        // Airborne control is halved: you commit to a jump rather than
        // steering through it. Applied to horizontal movement only, so the
        // jump arc itself is untouched.
        if (!grounded)
        {
            currentSpeed *= airControlMultiplier;
        }

        Vector3 moveDirection = transform.right * moveInput.x + transform.forward * moveInput.y;

        // On a ladder gravity is suspended (PlayerController.Ladder.cs).
        if (Climb(moveInput, moveDirection, grounded, walkSpeed, out Vector3 ladderMovement))
        {
            MoveBody(ladderMovement * Time.deltaTime, grounded);
            pace = new Vector3(ladderMovement.x, 0f, ladderMovement.z);
            lastHorizontalSpeed = pace.magnitude;
            return;
        }

        // Over the edge of a trench (PlayerController.Clamber.cs).
        if (!serving && Clamber(grounded, out Vector3 overMovement))
        {
            MoveBody(overMovement * Time.deltaTime, grounded);
            pace = moveDirection * currentSpeed;
            lastHorizontalSpeed = new Vector3(overMovement.x, 0f, overMovement.z).magnitude;
            return;
        }

        // Over sandbags (PlayerController.Vault.cs).
        if (!charging && !rooted && Vault(grounded, moveInput, moveDirection, pace.magnitude, out Vector3 vaultMovement))
        {
            MoveBody(vaultMovement * Time.deltaTime, grounded);
            lastHorizontalSpeed = new Vector3(vaultMovement.x, 0f, vaultMovement.z).magnitude;
            return;
        }

        if (grounded && !isCrouching && !rooted && GameSettings.Pressed(GameAction.Jump))
        {
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity.y += gravity * Time.deltaTime;

        // With the blade in his man he stands at once, or he would run through him.
        Vector3 wanted = moveDirection * currentSpeed;
        (pace.x, pace.z) = rooted ? (0f, 0f) : MoveRules.Toward(pace.x, pace.z, wanted.x, wanted.z, Time.deltaTime);

        if (serving)
        {
            pace = MortarCrew.Local.Step(transform.position);
        }

        Vector3 finalMovement = pace + LadderPush;
        finalMovement.y = verticalVelocity.y;

        Vector3 stoodAt = transform.position;
        MoveBody(finalMovement * Time.deltaTime, grounded);

        // Up against something: only what he still does along it counts, or he would hang on it for a
        // moment as he turns away.
        if ((characterController.collisionFlags & CollisionFlags.Sides) != 0 && Time.deltaTime > 0f)
        {
            Vector3 went = (transform.position - stoodAt) / Time.deltaTime;
            pace = Vector3.ClampMagnitude(new Vector3(went.x, 0f, went.z), pace.magnitude);
        }

        // His head hit something: down again at once, not when the jump is over.
        if (verticalVelocity.y > 0f && (characterController.collisionFlags & CollisionFlags.Above) != 0)
        {
            verticalVelocity.y = 0f;
        }

        lastHorizontalSpeed = new Vector3(finalMovement.x, 0f, finalMovement.z).magnitude;
    }

    // Moves him, but not past his own trench while both sides prepare (Front
    // Line). He slides along the line as along a wall.
    private void MoveBody(Vector3 motion, bool grounded)
    {
        TeamTicketManager rounds = TeamTicketManager.Instance;

        if (rounds == null || !rounds.TryGetHeldLine(OwnTeam, transform.position, out float past, out Vector3 forward))
        {
            characterController.Move(motion);
            return;
        }

        float ahead = Vector3.Dot(motion, forward);
        motion -= forward * Mathf.Clamp(past + ahead, 0f, Mathf.Max(0f, ahead));
        characterController.Move(motion);

        // Sliding along a slope or a wall can still carry him over.
        rounds.TryGetHeldLine(OwnTeam, transform.position, out past, out forward);

        if (past > 0.02f)
        {
            Vector3 back = -forward * Mathf.Min(past, sprintSpeed * 2f * Time.deltaTime);
            back.y = grounded ? -0.02f : 0f; // stays grounded
            characterController.Move(back);
        }
    }

    private PlayerTeam ownTeam;

    private Team OwnTeam
    {
        get
        {
            if (ownTeam == null)
            {
                ownTeam = GetComponent<PlayerTeam>();
            }

            return ownTeam != null ? ownTeam.team : Team.Neutral;
        }
    }

    // Hold Ctrl to crouch: shorter capsule, lower camera, slower movement,
    // no sprint or jump. Standing back up requires headroom.
    private void HandleCrouch(bool grounded)
    {
        if (!crouchCached)
        {
            crouchCached = true;
            standHeight = characterController.height;
            standCenter = characterController.center;

            if (playerCamera != null)
            {
                standCameraLocalY = playerCamera.transform.localPosition.y;
            }
        }

        bool wantsCrouch = GameSettings.Held(GameAction.Crouch) && !BayonetCharge.Busy || MortarCrew.Busy;

        if (wantsCrouch && !isCrouching)
        {
            isCrouching = true;

            float crouchHeight = standHeight * crouchHeightMultiplier;
            characterController.height = crouchHeight;
            characterController.center = standCenter - Vector3.up * (standHeight - crouchHeight) * 0.5f;
        }
        else if (!wantsCrouch && isCrouching && HasHeadroomToStand())
        {
            isCrouching = false;
            characterController.height = standHeight;
            characterController.center = standCenter;
        }

        if (playerCamera != null)
        {
            float targetY = isCrouching
                ? standCameraLocalY - standHeight * (1f - crouchHeightMultiplier)
                : standCameraLocalY;

            Vector3 cameraLocal = playerCamera.transform.localPosition;
            cameraLocal.y = Mathf.Lerp(cameraLocal.y - cameraLift - headHeld, targetY, 1f - Mathf.Exp(-Time.deltaTime * crouchCameraLerpSpeed)) + cameraLift + headHeld;
            playerCamera.transform.localPosition = cameraLocal;
        }
    }

    // The trench periscope: he sees from so many metres over his own eyes (BinocularView).
    private float cameraLift;

    public float CameraLift
    {
        get => cameraLift;
        set
        {
            if (playerCamera == null || value == cameraLift) return;
            playerCamera.transform.localPosition += Vector3.up * (value - cameraLift);
            cameraLift = value;
        }
    }

    private bool HasHeadroomToStand()
    {
        float crouchHeight = characterController.height;
        Vector3 castStart = transform.position + characterController.center + Vector3.up * (crouchHeight * 0.5f - characterController.radius);
        float castDistance = (standHeight - crouchHeight) + 0.05f;

        return !Physics.SphereCast(castStart, characterController.radius * 0.9f, Vector3.up, out _,
            castDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // Called every frame by PlayerNetworkHealth while this owner is downed or
    // dead. The controller itself is disabled then (no input, no look), but
    // gravity lives in HandleMovement, so without this a player downed
    // mid-jump or on a ladder would hang in the air until revived.
    // On the ground, downed or dead: whoever stands in him does not push him out.
    public void SetLying(bool lying)
    {
        if (characterController != null)
        {
            characterController.enableOverlapRecovery = !lying;
        }
    }

    public void ApplyIncapacitatedGravity(float deltaTime)
    {
        if (characterController == null || !characterController.enabled)
        {
            return;
        }

        // Going down kills any upward momentum from a jump or ladder climb.
        if (verticalVelocity.y > 0f)
        {
            verticalVelocity.y = 0f;
        }

        if (characterController.isGrounded && verticalVelocity.y < 0f)
        {
            verticalVelocity.y = -2f;
        }
        else
        {
            verticalVelocity.y += gravity * deltaTime;
        }

        characterController.Move(new Vector3(0f, verticalVelocity.y * deltaTime, 0f));
    }

    public void SetWeaponMoveSpeedMultiplier(float multiplier)
    {
        weaponMoveSpeedMultiplier = Mathf.Max(0f, multiplier);
    }

    // The unzoomed field of view, set by the weapon; look slows down when
    // the camera is zoomed in past it. 0 = no scaling.
    private float lookReferenceFieldOfView;

    // Degrees turned per unit of mouse movement now. mouseSensitivity is the
    // tuned base and the player's own setting scales it; zoomed in (aiming,
    // scopes) it is slower by the zoom, so the view moves about as far on
    // screen as at the hip (LookRules). Bots steer with it too.
    public float LookSpeed
    {
        get
        {
            float lookSpeed = mouseSensitivity * GameSettings.MouseSensitivity;

            if (playerCamera != null && lookReferenceFieldOfView > 0f)
            {
                lookSpeed *= LookRules.LookScale(playerCamera.fieldOfView, lookReferenceFieldOfView, GameSettings.AimSensitivity);
            }

            return lookSpeed;
        }
    }

    public void SetLookReferenceFieldOfView(float fieldOfView)
    {
        lookReferenceFieldOfView = fieldOfView;
    }

    public void ApplyEnvironmentSlow(float multiplier, float duration = 0.25f)
    {
        environmentSlowMultiplier = Mathf.Clamp01(multiplier);
        environmentSlowUntil = Time.time + duration;
    }

    // Kept separate from the slow so wire and duck boards can apply at once
    // and multiply out, rather than one silently overwriting the other.
    private float environmentBoostMultiplier = 1f;
    private float environmentBoostUntil;
    private PlayerNetworkSetup boosts;

    public void ApplyEnvironmentSpeedBoost(float multiplier, float duration = 0.25f)
    {
        environmentBoostMultiplier = Mathf.Max(1f, multiplier);
        environmentBoostUntil = Time.time + duration;
    }

    public void AddCameraRecoil(float pitchKick, float yawKick)
    {
        pitch -= pitchKick;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        transform.Rotate(Vector3.up * yawKick);
        AimCamera();
    }

    private void HandleCursor()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame && !FortificationBuilder.EscapeTaken)
        {
            UnlockCursor();
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ---- Server movement check ----
    // Movement is client-authoritative, so the server cannot stop a modified
    // client from moving its own transform. What it can do is notice movement
    // no legitimate client could produce and pull that player back to the last
    // plausible position. The rules:
    // - horizontal distance is paid from a speed budget that refills at the
    //   fastest legitimate speed (and does not refill while downed or dead);
    // - rising far above the last ground contact without a ladder is flying;
    // - nobody goes past his own trench while both sides prepare (Front Line);
    // - a long jump that lands on the player's own team spawn is a legitimate
    //   respawn teleport and re-bases the check.

    private const float ServerCorrectionGraceSeconds = 0.75f;
    private const float ServerBudgetSlackMeters = 1.5f;
    private const float ServerFastestBoost = 1.1f;
    private const float ServerHeldLineSlack = 1.5f;
    private const float ServerSpawnTeleportRadius = 4f;

    private static readonly RaycastHit[] serverGroundHits = new RaycastHit[8];

    private Vector3 serverLastValidPosition;
    private float serverMoveBudget;
    private float serverGroundedY;
    private float serverCorrectionGraceUntil;
    private int serverIgnoredCorrections;
    private PlayerNetworkHealth serverHealth;

    // Where this player stood over the last ~1.5 s, recorded every tick on
    // the server for hit checks (ServerValidation.DistanceToRecentBody).
    public PositionHistory ServerHistory { get; private set; }

    private float ServerMaxSpeed => sprintSpeed * ServerFastestBoost * serverSpeedTolerance
        * (boosts != null || TryGetComponent(out boosts) ? boosts.ServerSpeedBoost * boosts.ServerChargeSpeed : 1f);

    private float ServerMaxBudget => ServerMaxSpeed * serverMoveBurstSeconds + ServerBudgetSlackMeters;

    private void ServerResetMovementBaseline()
    {
        serverLastValidPosition = transform.position;
        serverGroundedY = transform.position.y;
        serverMoveBudget = ServerMaxBudget;
        serverIgnoredCorrections = 0;

        // A respawn teleport: where the player was before is not where anyone
        // can see them now.
        ServerHistory?.Clear();
    }

    private void ServerValidateMovement(float deltaTime)
    {
        if (Time.time < serverCorrectionGraceUntil)
        {
            return;
        }

        if (serverHealth == null)
        {
            serverHealth = GetComponent<PlayerNetworkHealth>();
        }

        bool alive = serverHealth == null || serverHealth.State == PlayerLifeState.Alive;

        // Downed and dead players do not earn new movement; anything still
        // banked covers the moves that were already in flight when they fell.
        if (alive)
        {
            serverMoveBudget = Mathf.Min(serverMoveBudget + ServerMaxSpeed * deltaTime, ServerMaxBudget);
        }

        Vector3 position = transform.position;
        Vector3 delta = position - serverLastValidPosition;
        float horizontal = new Vector2(delta.x, delta.z).magnitude;

        if (ServerIsGroundedOrClimbing(position) || position.y < serverGroundedY)
        {
            serverGroundedY = position.y;
        }

        bool tooFast = horizontal > serverMoveBudget;
        bool flying = position.y - serverGroundedY > jumpHeight + serverAscentSlack;

        bool pastLine = alive && TeamTicketManager.Instance != null
            && TeamTicketManager.Instance.TryGetHeldLine(OwnTeam, position, out float past, out _) && past > ServerHeldLineSlack;

        if (tooFast || flying || pastLine)
        {
            if (ServerIsOnOwnTeamSpawn(position))
            {
                ServerResetMovementBaseline();
                return;
            }

            Debug.Log("[Movement Server] Corrected " + ServerPlayerLabel() + ": "
                + (tooFast ? "moved " + horizontal.ToString("0.0") + "m with " + serverMoveBudget.ToString("0.0") + "m budget"
                    : flying ? "rose without support" : "went past the trench too early"));

            serverCorrectionGraceUntil = Time.time + ServerCorrectionGraceSeconds;
            serverMoveBudget = ServerMaxBudget;

            // Where he was may be past the line itself; sent back there he
            // could never put it right, and would be kicked for it.
            if (pastLine && TeamTicketManager.Instance.TryGetHeldLine(OwnTeam, serverLastValidPosition, out float lastPast, out _)
                && lastPast > ServerHeldLineSlack)
            {
                Transform spawn = TeamSpawnArea.GetSpawnPoint(OwnTeam);

                if (spawn != null)
                {
                    serverLastValidPosition = ClassSpawnManager.TryFindGround(spawn.position, out Vector3 ground) ? ground : spawn.position;
                }
            }

            serverGroundedY = serverLastValidPosition.y;

            // The NetworkTransform is client-authoritative, so the correction
            // below is a request: a legit client teleports back within the
            // grace window and the next check passes. A client that is still
            // out of bounds after several windows in a row is ignoring it, and
            // its position (which captures, hits, wire and crates all read)
            // cannot be trusted.
            serverIgnoredCorrections++;

            if (serverKickAfterIgnoredCorrections > 0 && serverIgnoredCorrections >= serverKickAfterIgnoredCorrections
                && Owner != null && Owner.IsActive)
            {
                Owner.Kick(FishNet.Managing.Server.KickReason.ExploitAttempt, FishNet.Managing.Logging.LoggingType.Common,
                    "[Movement Server] Kicked " + ServerPlayerLabel() + " for ignoring " + serverIgnoredCorrections
                    + " position corrections in a row.");
                return;
            }

            if (Owner != null && Owner.IsActive)
            {
                TargetCorrectPosition(Owner, serverLastValidPosition);
            }

            return;
        }

        serverIgnoredCorrections = 0;
        serverMoveBudget -= horizontal;
        serverLastValidPosition = position;
    }

    // "Name (client 3)" for the server log, so corrections can be traced to
    // a player.
    private string ServerPlayerLabel()
    {
        return Owner != null && Owner.IsValid
            ? JoinAuthenticator.GetPlayerName(Owner) + " (client " + Owner.ClientId + ")"
            : gameObject.name;
    }

    private bool ServerIsGroundedOrClimbing(Vector3 position)
    {
        int groundCount = Physics.RaycastNonAlloc(position + Vector3.up * 0.3f, Vector3.down, serverGroundHits, 0.9f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < groundCount; i++)
        {
            Collider hitCollider = serverGroundHits[i].collider;

            if (hitCollider != null && !hitCollider.transform.IsChildOf(transform))
            {
                return true;
            }
        }

        return LadderClimbZone.Near(position);
    }

    private bool ServerIsOnOwnTeamSpawn(Vector3 position)
    {
        PlayerTeam playerTeam = GetComponent<PlayerTeam>();

        if (playerTeam == null)
        {
            return false;
        }

        foreach (TeamSpawnArea area in FindObjectsByType<TeamSpawnArea>())
        {
            if (area.team != playerTeam.team)
            {
                continue;
            }

            if (Vector3.Distance(area.transform.position, position) <= ServerSpawnTeleportRadius)
            {
                return true;
            }

            foreach (Transform point in area.transform)
            {
                if (Vector3.Distance(point.position, position) <= ServerSpawnTeleportRadius)
                {
                    return true;
                }
            }
        }

        return false;
    }

    [TargetRpc]
    private void TargetCorrectPosition(NetworkConnection connection, Vector3 position)
    {
        // The CharacterController caches its position; it must be disabled
        // for a teleport to stick.
        bool controllerWasEnabled = characterController.enabled;
        characterController.enabled = false;
        transform.position = position;
        characterController.enabled = controllerWasEnabled;

        verticalVelocity = Vector3.zero;
    }
}
