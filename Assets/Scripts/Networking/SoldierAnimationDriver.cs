using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Animates the soldier rig other players see, which also carries the
// hitboxes:
// - 8-way walk/run blended from the body's real movement
// - what is in the hands follows the synced item slot: the class weapon
//   (rifle or pistol stance), grenade, shovel, or slot 4 equipment; the
//   primary goes on the back (or in the holster) while something else is held
// - aiming, firing, grenade throws and tool swings (upper body clips); the
//   grenade arm stays wound up while the pin is out (synced cook bit)
// - the same bolt, reload and draw the player sees in first person
//   (HeldActionRules): the weapon turns about the right hand's grip, the
//   right hand works the bolt and the left goes to the loading point
// - long guns: the weapon sits in the right hand and the left hand is pinned
//   to the fore-end (two-bone IK after the animation), so no floating hands
// - fingers close round whatever is held (LeftGrip / RightGrip layers, over
//   the clips)
// - crouch: hips lowered with the feet kept on the ground by IK, so a
//   crouched player's hitboxes really are lower
// - the upper body bends to the synced look pitch
// - downed or killed, a fall clip takes the whole body until he stands up
//   again (PlayFall, StandUp); a hit that does not drop him makes him
//   flinch (PlayHit)
// Inputs come from PlayerNetworkSetup.PoseBits (SoldierPoseRules). Lives on
// the Animator's object so OnAnimatorIK reaches it. The
// controller and every grip are built by Tools > Wire and Warfare > Set Up
// Soldier Animations. ExecuteAlways only so the editor previews get the
// crouch IK; the runtime logic is play-mode only.
[ExecuteAlways]
public partial class SoldierAnimationDriver : MonoBehaviour
{
    public Animator animator;
    public Transform movementRoot;

    [Tooltip("Seconds to smooth the walk/run blend.")]
    public float moveDamp = 0.12f;

    [Tooltip("How far the hips drop when crouched (m). Set from the player's capsule at runtime.")]
    public float crouchDrop = 0.45f;
    public float crouchLean = 10f;
    public float crouchBlendSpeed = 7f;
    public float pitchBlendSpeed = 10f;
    public float layerBlendSpeed = 10f;

    [Tooltip("Share of the look pitch the spine takes.")]
    [Range(0f, 1f)] public float pitchShare = 0.85f;

    [Tooltip("Above this the movement is a teleport (spawn, correction), not walking.")]
    public float maxTrackedSpeed = 12f;

    // Inputs: from the network in Play Mode; the editor previews set them.
    public float CrouchWeight { get; set; }
    public float PitchDegrees { get; set; }
    public bool Aiming { get; set; }
    public bool Sprinting { get; set; }

    // Editor previews: pose a stance before anything is in the hands.
    public HeldStance? StanceOverride { get; set; }

    // Pose bits from somewhere other than a player (garrison soldiers).
    public System.Func<ushort> poseSource;

    // Soles on the ground after the animation: the clips carry their own hip
    // height (measured up to half a metre above this rig's rest pose), so
    // the whole rig is moved up or down each frame until the lowest foot is
    // on the ground. groundHeight = the world height of that ground (null =
    // the movement root's, i.e. the player's feet).
    public bool groundFeet = true;
    public System.Func<float> groundHeight;
    public float groundOffset;

    // Measured on the soldier rig (rest pose, baked mesh): the toe bone is
    // 0.01 m above the sole, the foot (ankle) bone 0.12 m.
    private const float SoleUnderToes = 0.01f;
    private const float SoleUnderAnkle = 0.12f;
    private Transform[] groundBones;
    private float soleUnderGroundBones;

    // Where the soles are now (world height), from the foot bones.
    public bool SoleHeight(out float sole)
    {
        sole = 0f;

        if (groundBones == null || groundBones.Length == 0)
        {
            return false;
        }

        float lowest = float.MaxValue;

        foreach (Transform bone in groundBones)
        {
            lowest = Mathf.Min(lowest, bone.position.y);
        }

        sole = lowest - soleUnderGroundBones;
        return true;
    }

    public void GroundFeet()
    {
        if (!groundFeet || !SoleHeight(out float sole))
        {
            return;
        }

        float ground = (groundHeight != null ? groundHeight() : movementRoot != null ? movementRoot.position.y : transform.position.y) + groundOffset;
        float shift = ground - sole;

        if (Mathf.Abs(shift) > 0.001f)
        {
            transform.position += Vector3.up * shift;
        }
    }

    public int HeldSlot
    {
        get => heldSlot;
        set
        {
            if (value != heldSlot)
            {
                heldSlot = value;
                PlaceProps();

                // The melee key: the blow may be known here before the tool it is struck with.
                if (Application.isPlaying && !(action == HeldAction.Swing && Time.time - actionStart < 0.3f))
                {
                    StartAction(HeldAction.Draw, HeldActionRules.DrawSeconds);
                }
            }
        }
    }

    [Tooltip("How far the bolt handle comes back and a round is pressed in (m), as in first person.")]
    public float boltTravel = 0.085f;
    public float loadTravel = 0.03f;

    private sealed class Prop
    {
        public GameObject instance;
        public HeldStance stance;
        public bool grenade; // cooked and thrown
        public Vector3 gripPosition;
        public Quaternion gripRotation;
        public float gripScale;
        public WeaponVisuals.HandGrips grips;
        public bool leftHand;
        public bool leftHandOnlyAiming;
        public Vector2 shoulder;
        public Vector3 leftHandPosition;
        public Quaternion leftHandRotation;
        public bool stow;
        public GameObject sheath;
        public HumanBodyBones stowBone;
        public Vector3 stowPosition;
        public Quaternion stowRotation;
        public float stowScale;
        public bool toEyes;
        public bool upright;    // the periscope: wherever he looks
        public Vector3 eyePoint;

        // For a blow with it: which way it runs, measured once.
        public bool edged, oneHanded;
        public ToolShape tool;
        public float swungAt;
    }

    private readonly Prop[] props = new Prop[SoldierPoseRules.MaxSlot + 1]; // by slot, 1-5
    private int heldSlot = 1;

    // How much further back a slung gun hangs, over a pack (SoldierKit).
    public float PackDepth { get; set; }

    // How what hangs at his hip is turned to hang inside a coat, in the hips' own axes (SoldierKit).
    private Quaternion stowTurn = Quaternion.identity;

    public Quaternion StowTurn
    {
        set { stowTurn = value; PlaceProps(); }
    }

    private PlayerNetworkHealth health;
    private PlayerNetworkSetup setup;
    private Vector3 lastPosition;

    // How fast he is moving over the ground (SoldierRagdoll).
    public Vector3 Velocity { get; private set; }
    private bool hasLastPosition;
    private int holdLayer = -1, leftGripLayer = -1, rightGripLayer = -1, upperLayer = -1;
    private float holdWeight, rightGripWeight, leftHandWeight, eyeWeight;
    private Transform[] spineBones;
    private Transform rightHand, rightUpperArm, rightForearm, leftUpperArm, leftForearm, leftHand;

    // Shared actions (bolt, reload, draw) and the held grenade wind-up.
    private HeldAction action;
    private float actionStart, actionDuration = 1f;
    private int actionStrokes = 1;
    private bool actionBolt;
    private float pendingBoltAt = -1f, pendingBoltSeconds;
    private HeldAction pendingBolt = HeldAction.Bolt; // or the pump
    private bool throwHeld, thrownOut, hasThrowSpeed;
    private HeldAction previewAction;
    private float previewTime;
    private int previewStrokes = 1;
    private bool previewBolt;

    private static readonly int MoveXId = Animator.StringToHash("MoveX");
    private static readonly int MoveZId = Animator.StringToHash("MoveZ");
    private static readonly int AimId = Animator.StringToHash("Aim");
    private static readonly int StanceId = Animator.StringToHash("Stance");
    private const float ThrowClipSeconds = 2.333f;

    // The grenade flies the moment he lets go: the arm must not come after it
    // (this fast, the rest takes as long as in first person).
    private const float ThrowPace = 1.8f;
    private static readonly int ThrowId = Animator.StringToHash("Throw");
    private static readonly int ThrowSpeedId = Animator.StringToHash("ThrowSpeed");

    // ---- Falling and getting hit (clips put in by SoldierAnimationSetup) ----

    private static readonly int[] FallIds =
        { Animator.StringToHash("Fall1"), Animator.StringToHash("Fall2"), Animator.StringToHash("Fall3") };
    private static readonly int LocomotionId = Animator.StringToHash("Locomotion");
    private static readonly int EmptyId = Animator.StringToHash("Empty");
    private static readonly int[] HitIds = { Animator.StringToHash("Hit1"), Animator.StringToHash("Hit2") };

    // The clips start standing: his feet are put on the ground at the start
    // and the rig is left at that height for the rest of the fall.
    private const float FallGroundSeconds = 0.12f;
    private const float HitInterval = 0.3f;

    private int hitLayer = -1;
    private int fallId;
    private float fallStarted;
    private float nextHit;

    // Down (or dead): a fall clip has the body until StandUp.
    public bool Fallen { get; private set; }

    // The breech of the gun in his hands, and the gun's own axes.
    public bool TryGetBreech(out Vector3 position, out Quaternion frame)
    {
        Prop held = props[1];
        position = Vector3.zero;
        frame = Quaternion.identity;

        if (heldSlot != 1 || held == null || held.instance == null || held.grips == null || !held.grips.valid)
        {
            return false;
        }

        held.grips.Breech(held.instance.transform, out position, out frame);
        return true;
    }

    // False if this rig cannot (hidden, or no clips): the caller lays the
    // body down itself. instant = already lying there (joined late).
    public bool PlayFall(int fall, bool instant)
    {
        if (!Application.isPlaying || animator == null || !animator.gameObject.activeInHierarchy
            || animator.runtimeAnimatorController == null)
        {
            return false;
        }

        int id = FallIds[Mathf.Clamp(fall, 0, FallIds.Length - 1)];
        animator.enabled = true;

        if (!animator.HasState(0, id))
        {
            return false;
        }

        Fallen = true;
        LookYaw = 0f;
        fallId = id;
        fallStarted = Time.time;
        action = HeldAction.None;
        pendingBoltAt = -1f;

        if (throwHeld)
        {
            ReleaseThrow();
        }

        if (!instant)
        {
            animator.CrossFadeInFixedTime(id, 0.08f, 0, 0f);
            return true;
        }

        CrouchWeight = 0f;
        PitchDegrees = 0f;
        FadeForFall(1f);
        animator.Play(id, 0, 0f);
        animator.Update(0f);
        GroundFeet();
        animator.Play(id, 0, 1f);
        animator.Update(0f);
        fallStarted = Time.time - 1f;
        return true;
    }

    // Revived, or the post manned again.
    public void StandUp()
    {
        if (!Fallen)
        {
            return;
        }

        Fallen = false;
        hasLastPosition = false;

        if (animator == null || !animator.gameObject.activeInHierarchy)
        {
            return;
        }

        animator.enabled = true;
        animator.CrossFadeInFixedTime(LocomotionId, 0.3f, 0, 0f);

        foreach (int layer in new[] { upperLayer, hitLayer })
        {
            if (layer >= 0)
            {
                animator.Play(EmptyId, layer, 0f);
                animator.SetLayerWeight(layer, 1f);
            }
        }
    }

    // When he was last seen to flinch.
    public float HitAt { get; private set; } = -99f;

    // A flinch of the back and head; the hands stay on what they hold.
    public void PlayHit()
    {
        if (Fallen || hitLayer < 0 || animator == null || !animator.isActiveAndEnabled || Time.time < nextHit)
        {
            return;
        }

        HitAt = Time.time;
        nextHit = Time.time + HitInterval;
        animator.CrossFadeInFixedTime(HitIds[Random.Range(0, HitIds.Length)], 0.04f, hitLayer, 0f);
    }

    private void UpdateFall()
    {
        SetUnseen(false);       // he lies as he fell from then on: right, whoever sees it

        // Come to rest: nothing left to animate until he gets up.
        if (!animator.enabled)
        {
            return;
        }

        float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
        CrouchWeight = Mathf.Lerp(CrouchWeight, 0f, k);
        PitchDegrees = Mathf.Lerp(PitchDegrees, 0f, k);
        FadeForFall(k);

        if (Time.time - fallStarted > 0.5f && !animator.IsInTransition(0))
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

            if (info.shortNameHash == fallId && info.normalizedTime >= 1f)
            {
                animator.enabled = false;
            }
        }
    }

    // The clip takes the whole body; only the right hand stays closed on
    // what it held.
    private void FadeForFall(float k)
    {
        holdWeight = Mathf.Lerp(holdWeight, 0f, k);
        leftHandWeight = Mathf.Lerp(leftHandWeight, 0f, k);
        rightGripWeight = Mathf.Lerp(rightGripWeight, 1f, k);

        if (holdLayer >= 0) animator.SetLayerWeight(holdLayer, holdWeight);
        if (leftGripLayer >= 0) animator.SetLayerWeight(leftGripLayer, leftHandWeight);
        if (rightGripLayer >= 0) animator.SetLayerWeight(rightGripLayer, rightGripWeight);
        if (upperLayer >= 0) animator.SetLayerWeight(upperLayer, Mathf.Lerp(animator.GetLayerWeight(upperLayer), 0f, k));
        if (hitLayer >= 0) animator.SetLayerWeight(hitLayer, Mathf.Lerp(animator.GetLayerWeight(hitLayer), 0f, k));
    }

    public HeldStance Stance
    {
        get
        {
            if (StanceOverride.HasValue)
            {
                return StanceOverride.Value;
            }

            Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
            return held != null ? held.stance : heldSlot == 1 ? HeldStance.Rifle : HeldStance.Kit;
        }
    }

    private void Start()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (movementRoot == null)
        {
            movementRoot = transform;
        }

        health = GetComponentInParent<PlayerNetworkHealth>();
        setup = GetComponentInParent<PlayerNetworkSetup>();
        CacheRig();

        // Hips drop as far as the player's camera does when crouching.
        PlayerController controller = GetComponentInParent<PlayerController>();
        CharacterController capsule = GetComponentInParent<CharacterController>();

        if (controller != null && capsule != null)
        {
            crouchDrop = Mathf.Clamp(capsule.height * (1f - controller.crouchHeightMultiplier), 0.2f, 0.7f);
        }
    }

    public void CacheRig()
    {
        if (animator == null)
        {
            return;
        }

        bool hasController = animator.runtimeAnimatorController != null;
        holdLayer = hasController ? animator.GetLayerIndex("Hold") : -1;
        leftGripLayer = hasController ? animator.GetLayerIndex("LeftGrip") : -1;
        rightGripLayer = hasController ? animator.GetLayerIndex("RightGrip") : -1;
        upperLayer = hasController ? animator.GetLayerIndex("Upper") : -1;
        hitLayer = hasController ? animator.GetLayerIndex("Hit") : -1;
        hasThrowSpeed = false;

        if (hasController)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                hasThrowSpeed |= parameter.nameHash == ThrowSpeedId;
            }
        }

        if (!animator.isHuman)
        {
            return;
        }

        var bones = new System.Collections.Generic.List<Transform>();

        foreach (HumanBodyBones bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
        {
            Transform t = animator.GetBoneTransform(bone);

            if (t != null)
            {
                bones.Add(t);
            }
        }

        spineBones = bones.ToArray();
        Transform leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        Transform rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

        if (leftToes != null && rightToes != null)
        {
            groundBones = new[] { leftToes, rightToes };
            soleUnderGroundBones = SoleUnderToes;
        }
        else if (leftFoot != null && rightFoot != null)
        {
            groundBones = new[] { leftFoot, rightFoot };
            soleUnderGroundBones = SoleUnderAnkle;
        }

        rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
    }

    private void Update()
    {
        if (!Application.isPlaying || animator == null)
        {
            return;
        }

        if (Fallen)
        {
            UpdateFall();
            return;
        }

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            if (animator.enabled)
            {
                animator.enabled = false;
            }

            hasLastPosition = false;
            return;
        }

        if (!animator.enabled)
        {
            animator.enabled = true;
        }

        LookWhoSees();
        float dt = Time.deltaTime;
        Vector3 position = movementRoot.position;
        Vector3 velocity = Vector3.zero;

        if (hasLastPosition && dt > 0f)
        {
            velocity = (position - lastPosition) / dt;
            velocity.y = 0f;

            if (velocity.magnitude > maxTrackedSpeed)
            {
                velocity = Vector3.zero;
            }
        }

        lastPosition = position;
        Velocity = velocity;
        hasLastPosition = true;

        Quaternion yaw = Quaternion.Euler(0f, movementRoot.eulerAngles.y, 0f);
        Vector3 local = Quaternion.Inverse(yaw) * velocity;

        if (local.sqrMagnitude < 0.04f)
        {
            local = Vector3.zero;
        }

        ushort pose = poseSource != null ? poseSource() : setup != null ? setup.PoseBits : (ushort)0;
        HeldSlot = SoldierPoseRules.HeldSlot(pose);
        Sprinting = SoldierPoseRules.IsSprinting(pose);
        Aiming = SoldierPoseRules.IsAiming(pose);

        UpdateClimb(position, dt);
        UpdateLanding();
        UpdateTurn(local == Vector3.zero && climbWeight <= 0f && airWeight <= 0f, dt);

        // Nobody runs in the air.
        local *= climbWeight > 0f ? 0f : 1f - airWeight * 0.8f;

        animator.SetFloat(MoveXId, local.x, moveDamp, dt);
        animator.SetFloat(MoveZId, local.z, moveDamp, dt);

        float blend = 1f - Mathf.Exp(-crouchBlendSpeed * dt);
        CrouchWeight = Mathf.Lerp(CrouchWeight, SoldierPoseRules.IsCrouching(pose) ? 1f : 0f, blend);

        float pitchTarget = Sprinting ? 0f : SoldierPoseRules.Pitch(pose);
        PitchDegrees = Mathf.Lerp(PitchDegrees, pitchTarget, 1f - Mathf.Exp(-pitchBlendSpeed * dt));

        bool cooking = SoldierPoseRules.IsCooking(pose) && (heldSlot == SoldierPoseRules.GrenadeSlot || HeldGrenade != null);

        if (cooking && !throwHeld)
        {
            HoldThrow();
        }
        else if (!cooking && throwHeld)
        {
            ReleaseThrow();
        }

        if (pendingBoltAt > 0f && Time.time >= pendingBoltAt)
        {
            pendingBoltAt = -1f;

            if (action != HeldAction.Reload && action != HeldAction.Draw)
            {
                StartAction(pendingBolt, pendingBoltSeconds);
            }
        }

        // The garrison's men are told when by their own view.
        if (poseSource == null)
        {
            LookAbout(AtEase(local), PlayerLookDegrees);
        }

        ApplyToAnimator(dt);
    }

    // Straight into the pose he is in, having been switched off till now: the
    // player's own soldier as he dies (PlayerNetworkHealth).
    public void SnapToPose()
    {
        if (animator == null || rightHand == null)
        {
            Start();
        }

        ushort pose = poseSource != null ? poseSource() : setup != null ? setup.PoseBits : (ushort)0;
        HeldSlot = SoldierPoseRules.HeldSlot(pose);
        Sprinting = SoldierPoseRules.IsSprinting(pose);
        Aiming = SoldierPoseRules.IsAiming(pose);
        CrouchWeight = SoldierPoseRules.IsCrouching(pose) ? 1f : 0f;
        PitchDegrees = Sprinting ? 0f : SoldierPoseRules.Pitch(pose);
        action = HeldAction.None;
        turnWeight = 0f;
        animator.enabled = true;

        // Twice: the arms and the aim blend into each other.
        for (int i = 0; i < 2; i++)
        {
            ApplyToAnimator(0f);
            animator.Update(0.3f);
        }

        PostAnimate();
    }

    // Stance, aim and layer weights. dt 0 = snap (editor previews).
    public void ApplyToAnimator(float dt)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        HeldStance stance = Stance;
        bool canAim = stance == HeldStance.Rifle || stance == HeldStance.Pistol;
        animator.SetInteger(StanceId, (int)stance);
        animator.SetBool(AimId, Aiming && canAim && !Sprinting && !FromAbove(heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null));

        float k = dt > 0f ? 1f - Mathf.Exp(-layerBlendSpeed * dt) : 1f;
        holdWeight = Mathf.Lerp(holdWeight, stance == HeldStance.Rifle && !handsOnRungs ? 1f : 0f, k);
        rightGripWeight = Mathf.Lerp(rightGripWeight, stance == HeldStance.Rifle && !handsOnRungs ? 0f : 1f, k);

        if (holdLayer >= 0)
        {
            animator.SetLayerWeight(holdLayer, holdWeight);
        }

        if (rightGripLayer >= 0)
        {
            animator.SetLayerWeight(rightGripLayer, rightGripWeight);
        }

        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        bool busy = upperLayer >= 0 && (InUpperState(ThrowId) || Swinging);
        bool looking = held != null && held.toEyes && Aiming && !Sprinting && !busy;
        eyeWeight = Mathf.Lerp(eyeWeight, looking ? 1f : 0f, dt > 0f ? 1f - Mathf.Exp(-10f * dt) : 1f);
        bool wantLeft = held != null && held.leftHand && !busy && !handsOnRungs && !atEdge && (!held.leftHandOnlyAiming || animator.GetBool(AimId) || looking || CurrentPose().level > 0.1f);
        leftHandWeight = Mathf.Lerp(leftHandWeight, wantLeft ? 1f : 0f, dt > 0f ? 1f - Mathf.Exp(-12f * dt) : 1f);

        // Left fingers close round the fore-end whenever the hand is on it, and
        // round what it loads.
        if (leftGripLayer >= 0)
        {
            HeldPose pose = CurrentPose();
            animator.SetLayerWeight(leftGripLayer, Swinging || handsOnRungs ? 1f : Mathf.Max(leftHandWeight, Mathf.Max(pose.leftToLoad, pose.leftToPouch)));
        }
    }

    private bool InUpperState(int stateHash)
    {
        return animator.GetCurrentAnimatorStateInfo(upperLayer).shortNameHash == stateHash
            || (animator.IsInTransition(upperLayer) && animator.GetNextAnimatorStateInfo(upperLayer).shortNameHash == stateHash);
    }

    private void LateUpdate()
    {
        if (Application.isPlaying && !unseen)
        {
            PostAnimate();
        }
    }

    // After the animation: spine pitch, then the left hand onto the weapon.
    public void PostAnimate()
    {
        if (animator == null || !animator.enabled)
        {
            return;
        }

        SettleHeld();

        if (Fallen)
        {
            if (Time.time - fallStarted < FallGroundSeconds)
            {
                GroundFeet();
                GunParts.Settle(gameObject);
            }

            ApplyPitch();
            return;
        }

        GroundFeet();
        TurnFeet();
        ClimbBody();
        ApplyPitch();
        ApplyLook();
        // Nothing is done with a gun on his back: moved there, it would not be put
        // right again (SettleHeld).
        HeldPose pose = handsOnRungs ? default : CurrentPose();
        HideThrownGrenade();

        if (Swinging)
        {
            ApplySwing();
            return;
        }

        HoldLow();
        SeatGun();
        ApplyAction(pose);
        RaiseToEyes();
        PlaceLeftHand(pose);
        if (!HoldMortar(pose)) ApplyHands(pose);
        MoveMask();
        ClimbLimbs();
    }

    // Back to its place in the hand every frame. ApplyAction moves the gun
    // apart from the hand (the hand may be at the bolt), and the next frame
    // must not start from there: every bolt used to leave the rifle a little
    // further off, until it hung in the air metres away.
    private void SettleHeld()
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;

        if (held != null && held.instance != null && held.instance.transform.parent == rightHand)
        {
            held.instance.transform.SetLocalPositionAndRotation(held.gripPosition, held.gripRotation);
        }
    }

    // The animations hold a short gun: across him at the hip, under his chin when aimed, so
    // that the butt of a long one is deep in his chest. Here it is brought out before the chest
    // (WorldWeapon.shoulder.x), and aimed into the hollow of his shoulder (.y further out),
    // that shoulder drawn back and his cheek laid down on the stock.
    public const float AimAside = 0.115f;
    private const float AimTurn = 16f, ShoulderTurn = 14f, NeckTilt = 17f, HeadTilt = 10f; // metres, degrees
    private const float SlideMost = 0.09f;
    private static readonly HumanBodyBones[] shoulders = { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder };
    private float shouldered;

    private void SeatGun()
    {
        shouldered = Application.isPlaying ? Mathf.MoveTowards(shouldered, Aiming && !Sprinting ? 1f : 0f, Time.deltaTime * 6f) : Aiming ? 1f : 0f;
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;

        if (held == null || held.shoulder == Vector2.zero || FromAbove(held) || held.instance == null || held.grips == null || !held.grips.valid || handsOnRungs || holdWeight < 0.01f
            || held.stance != HeldStance.Rifle || rightHand == null || rightUpperArm == null || rightForearm == null)
        {
            return;
        }

        Transform root = movementRoot != null ? movementRoot : transform;
        Quaternion frame = held.grips.Frame(held.instance.transform.rotation), turned = rightHand.rotation;
        float aimed = HeldActionRules.Ease(shouldered) * holdWeight;
        Vector3 target = rightHand.position + root.forward * (held.shoulder.x * (holdWeight - aimed)) + frame * new Vector3(AimAside, 0f, held.shoulder.y) * aimed;

        if (aimed > 0.001f && spineBones != null && spineBones.Length > 0 && animator.isHuman)
        {
            Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck), head = animator.GetBoneTransform(HumanBodyBones.Head);
            Quaternion looked = head != null ? head.rotation : Quaternion.identity;
            Quaternion step = Quaternion.AngleAxis(AimTurn * aimed / spineBones.Length, root.up);
            foreach (Transform bone in spineBones) bone.rotation = step * bone.rotation;

            // The right shoulder back, the left one after the fore-end.
            foreach (HumanBodyBones side in shoulders)
            {
                Transform shoulder = animator.GetBoneTransform(side);
                if (shoulder != null) shoulder.rotation = Quaternion.AngleAxis(ShoulderTurn * aimed, root.up) * shoulder.rotation;
            }

            Vector3 barrel = frame * Vector3.forward;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-NeckTilt * aimed, barrel) * Quaternion.AngleAxis(-AimTurn * aimed, root.up) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(-HeadTilt * aimed, barrel) * looked;
        }

        SolveTwoBone(rightUpperArm, rightForearm, rightHand, target, turned, 1f);
    }

    // The elite Support's machine guns (WeaponVisuals.HandGrips.fromAbove; the user's wish, after Battlefield 1's Sentry):
    // at his right hip, his left hand from above on the handle, never at the shoulder. The barrel
    // goes where he looks while he aims or shoots; else it is let down a little across him.
    // From his hips: how far aside the gun is, and where his left hand comes to, whichever gun it is. Well forward, or
    // that arm is bent at a right angle (the user).
    private const float LowAside = 0.17f;
    private static readonly Vector2 LowHand = new Vector2(0.21f, 0.5f);
    private static readonly Vector3 LowElbow = new Vector3(-0.85f, 0.42f, 0.1f);
    private static readonly Vector3 LowTucked = new Vector3(0.6f, -0.1f, -1f); // his right elbow: back along his side, not out from it (the user: it stuck out)
    private static readonly Vector3 LowAtEase = new Vector3(11f, -14f, 0f), LowAtRun = new Vector3(17f, -38f, 0f);
    private const float LowTurn = 20f, LowKick = 0.014f, LowStays = 0.9f; // degrees, metres, seconds
    private float levelled;

    private static bool FromAbove(Prop held) => held != null && held.stance == HeldStance.Rifle && held.grips != null && held.grips.valid && held.grips.fromAbove;

    private void HoldLow()
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        bool shot = Application.isPlaying && Time.time - climbShotAt < LowStays;
        float to = !Sprinting && (Aiming || shot) ? 1f : 0f;
        levelled = Application.isPlaying ? Mathf.MoveTowards(levelled, to, Time.deltaTime * (shot ? 12f : 5f)) : to;

        if (!FromAbove(held) || held.instance == null || handsOnRungs || holdWeight < 0.01f || !animator.isHuman || rightHand == null || rightUpperArm == null || rightForearm == null)
        {
            return;
        }

        Transform root = movementRoot != null ? movementRoot : transform, hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);

        // His left shoulder forward, for the reach.
        if (spineBones != null && spineBones.Length > 0 && neck != null)
        {
            Quaternion looked = neck.rotation, step = Quaternion.AngleAxis(LowTurn * holdWeight / spineBones.Length, root.up);
            foreach (Transform bone in spineBones) bone.rotation = step * bone.rotation;
            neck.rotation = looked;
        }

        Quaternion ahead = Quaternion.LookRotation(root.forward, Vector3.up), look = Quaternion.AngleAxis(PitchDegrees, root.right) * ahead;
        float level = HeldActionRules.Ease(levelled);
        Quaternion barrel = Quaternion.Slerp(look * Quaternion.Euler(Sprinting ? LowAtRun : LowAtEase), look, level);
        Vector3 apart = Quaternion.Inverse(held.grips.Frame(Quaternion.identity)) * (held.grips.leftGrip - held.grips.rightGrip) * held.instance.transform.lossyScale.x;
        Vector3 grip = hips.position + ahead * new Vector3(LowAside, Mathf.Clamp(LowHand.x - apart.y, -0.06f, 0.1f), Mathf.Clamp(LowHand.y - apart.z, 0.02f, 0.22f));
        if (shot) grip += barrel * Vector3.back * (LowKick * Mathf.Exp(-22f * (Time.time - climbShotAt)));

        Transform gun = held.instance.transform;
        Quaternion gunTurn = barrel * Quaternion.Inverse(held.grips.Frame(Quaternion.identity)), handTurn = gunTurn * Quaternion.Inverse(held.gripRotation);
        Vector3 gunAt = grip - gunTurn * (held.grips.rightGrip * gun.lossyScale.x);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, gunAt - handTurn * (held.gripPosition * rightHand.lossyScale.x), handTurn, holdWeight);
        GunParts.SwingElbow(rightUpperArm, rightForearm, rightHand, root.rotation * LowTucked, holdWeight);
    }

    // A gun held further out than his left arm is long: the hand takes it further back.
    private Vector3 WithinReach(Prop held, Transform weapon, Vector3 target)
    {
        if (held.shoulder == Vector2.zero || FromAbove(held) || held.stance != HeldStance.Rifle || held.grips == null || !held.grips.valid) return target;
        Vector3 back = held.grips.Frame(weapon.rotation) * Vector3.back, from = target - leftUpperArm.position;
        float arm = Vector3.Distance(leftUpperArm.position, leftForearm.position) + Vector3.Distance(leftForearm.position, leftHand.position) - 0.004f;
        if (from.sqrMagnitude <= arm * arm) return target;
        float b = Vector3.Dot(from, back), c = from.sqrMagnitude - arm * arm, under = b * b - c;
        return target + back * Mathf.Clamp(under > 0f ? -b - Mathf.Sqrt(under) : -b, 0f, SlideMost);
    }

    // Binoculars: the right hand brings them up so the eyepieces are at his
    // eyes, looking where he looks; the left hand then takes its own side.
    // The periscope the same, but upright.
    private void RaiseToEyes()
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        Transform head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

        if (held == null || !held.toEyes || held.instance == null || eyeWeight < 0.01f || head == null
            || rightHand == null || rightUpperArm == null || rightForearm == null)
        {
            return;
        }

        Transform root = movementRoot != null ? movementRoot : transform;
        Quaternion look = Quaternion.AngleAxis(held.upright ? 0f : PitchDegrees, root.right) * Quaternion.LookRotation(root.forward, Vector3.up);
        Vector3 eyes = head.position + look * EyesFromHead;
        Vector3 itemPosition = eyes - look * (held.eyePoint * held.instance.transform.lossyScale.x);
        Quaternion handRotation = look * Quaternion.Inverse(held.gripRotation);
        Vector3 handPosition = itemPosition - handRotation * (held.gripPosition * rightHand.lossyScale.x);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, handPosition, handRotation, eyeWeight);
    }

    // The whistle: its mouthpiece (eyePoint) at his lips, the rest straight out.
    private void RaiseToLips(Transform head, float weight)
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;

        if (held == null || held.instance == null)
        {
            return;
        }

        Transform root = movementRoot != null ? movementRoot : transform;
        Quaternion look = Quaternion.AngleAxis(PitchDegrees, root.right) * Quaternion.LookRotation(root.forward, Vector3.up);
        Vector3 item = head.position + look * LipsFromHead - look * (held.eyePoint * held.instance.transform.lossyScale.x);
        Quaternion hand = look * Quaternion.Inverse(held.gripRotation);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, item - hand * (held.gripPosition * rightHand.lossyScale.x), hand, weight);
    }

    private static readonly Vector3 LipsFromHead = new Vector3(0f, 0.015f, 0.125f);

    // Just in front of the eyes, from the head bone, looking straight ahead.
    private static readonly Vector3 EyesFromHead = new Vector3(0f, 0.08f, 0.1f);

    // Bends the spine after the animation is written, so the weapon, head and
    // hitboxes all follow where the player looks. The chest is brought back
    // up from the crouch lean, so a crouched soldier still aims level.
    private void ApplyPitch()
    {
        float bend = PitchDegrees * pitchShare - crouchLean * Low;

        if (spineBones == null || spineBones.Length == 0 || Mathf.Abs(bend) < 0.1f)
        {
            return;
        }

        Vector3 axis = (movementRoot != null ? movementRoot : transform).right;
        Quaternion step = Quaternion.AngleAxis(bend / spineBones.Length, axis);

        foreach (Transform bone in spineBones)
        {
            bone.rotation = step * bone.rotation;
        }
    }

    // His head turned from the way he faces (degrees, positive = right). To
    // look at only: this is the soldier others see, so the player himself
    // never does, and it says nothing about where he aims.
    public float LookYaw { get; set; }

    public const float BotLookDegrees = 38f;
    private const float PlayerLookDegrees = 28f;
    private const float LookSpeed = 70f;
    private float lookGoal;
    private float nextLookAt;

    // One way and another, now and then straight ahead, while he is free to;
    // quickly back to the front the moment he is not.
    public void LookAbout(bool free, float degrees)
    {
        if (!free)
        {
            lookGoal = 0f;
            nextLookAt = Time.time + Random.Range(1f, 2.5f);
        }
        else if (Time.time >= nextLookAt)
        {
            lookGoal = Random.value < 0.3f ? 0f : Random.Range(-degrees, degrees);
            nextLookAt = Time.time + Random.Range(1.6f, 4.5f);
        }

        MoveHead(free ? LookSpeed : LookSpeed * 4f);
    }

    // At something that caught his eye or ear, as far as a neck goes (a garrison man's).
    public void LookTo(float degrees)
    {
        lookGoal = Mathf.Clamp(degrees, -FurthestLook, FurthestLook);
        nextLookAt = Time.time + Random.Range(0.3f, 1f);
        MoveHead(LookSpeed * 4f);
    }

    private const float FurthestLook = 65f;

    private void MoveHead(float speed)
    {
        float left = Mathf.Abs(lookGoal - LookYaw);
        LookYaw = Mathf.MoveTowards(LookYaw, lookGoal, speed * Mathf.Clamp(left / 12f, 0.25f, 1f) * Time.deltaTime);
    }

    // A player looks about while he stands with nothing to do: his head is
    // what others shoot at, so it is still whenever he moves or fights.
    private bool AtEase(Vector3 localVelocity)
    {
        return localVelocity == Vector3.zero && !Aiming && !Sprinting && !throwHeld && action == HeldAction.None
            && Time.time >= nextHit
            && (upperLayer < 0 || (!animator.IsInTransition(upperLayer) && animator.GetCurrentAnimatorStateInfo(upperLayer).shortNameHash == EmptyId));
    }

    private void ApplyLook()
    {
        if (Mathf.Abs(LookYaw) < 0.1f || !animator.isHuman)
        {
            return;
        }

        Vector3 up = movementRoot != null ? movementRoot.up : Vector3.up;
        Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        float inNeck = neck != null ? 0.4f : 0f;

        if (neck != null)
        {
            neck.rotation = Quaternion.AngleAxis(LookYaw * inNeck, up) * neck.rotation;
        }

        if (head != null)
        {
            head.rotation = Quaternion.AngleAxis(LookYaw * (1f - inNeck), up) * head.rotation;
        }
    }

    // The left hand on the fore-end, or on its way to the loading point.
    private void PlaceLeftHand(HeldPose pose)
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;

        if (held == null || held.instance == null || !held.instance.activeSelf
            || leftUpperArm == null || leftForearm == null || leftHand == null)
        {
            return;
        }

        Transform weapon = held.instance.transform;
        float weight = held.leftHand ? leftHandWeight : 0f;
        Vector3 target = held.leftHand ? weapon.TransformPoint(held.leftHandPosition) : leftHand.position;
        Quaternion targetRotation = held.leftHand ? weapon.rotation * held.leftHandRotation : leftHand.rotation;
        WeaponVisuals.HandGrips g = held.grips;

        if (held.leftHand && g != null)
        {
            target += g.PumpShift(pose, weapon.rotation);
        }

        if (held.leftHand)
        {
            target = WithinReach(held, weapon, target);
        }

        bool gun = g != null && g.valid && g.load && (held.stance == HeldStance.Rifle || held.stance == HeldStance.Pistol);

        if (gun)
        {
            // The pouches at the front of his belt, left of the buckle.
            Transform root = movementRoot != null ? movementRoot : transform;
            Transform hips = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 belt = (hips != null ? hips.position : root.position + Vector3.up) + root.rotation * PouchFromHips;
            GunParts.LeftHand(pose, g, weapon, loadTravel, belt,
                root.rotation * GunParts.LeftHandTurn(new Vector3(0.6f, -0.75f, 0.15f), Vector3.back), ref target, ref targetRotation);
            weight = Mathf.Max(weight, Mathf.Max(pose.leftToLoad, pose.leftToPouch));
        }

        if (weight >= 0.01f && FromAbove(held))
        {
            Transform root = movementRoot != null ? movementRoot : transform;
            GunParts.ReachOver(leftUpperArm, leftForearm, leftHand, target, targetRotation, root.rotation * LowElbow, weight, weight * (1f - Mathf.Max(pose.leftToLoad, pose.leftToPouch)));
        }
        else if (weight >= 0.01f)
        {
            GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, target, targetRotation, weight, gun ? Mathf.Max(pose.leftToLoad, pose.leftToPouch) : 0f);
        }

        if (gun && poseSource == null && held.grips.HasLegs && !FromAbove(held))
        {
            // A player's: the garrison's stand at a window, where there is no room for them.
            legs = Mathf.MoveTowards(legs, Aiming ? 1f : 0f, Time.deltaTime * 4f);
            GunParts.Of(weapon, g).Legs = HeldActionRules.Ease(legs);
        }

        if (gun && (!pose.IsRest || weapon.TryGetComponent(out GunParts _)))
        {
            GunParts.Of(weapon, g).Apply(pose, g, leftHand, boltTravel, loadTravel);
        }
    }

    private float legs;
    private static readonly Vector3 PistolReady = new Vector3(0.1f, 0.36f, 0.36f);
    private static readonly Vector3 PouchFromHips = new Vector3(-0.17f, 0.1f, 0.2f);

    // ---- Shared actions (HeldActionRules): what the player sees in first person ----

    // Editor previews: show an action part way through (None = off).
    public void PreviewAction(HeldAction previewed, float t, int strokes = 1, bool boltAction = false)
    {
        previewAction = previewed;
        previewTime = t;
        previewStrokes = strokes;
        previewBolt = boltAction;
    }

    private void StartAction(HeldAction next, float seconds, int strokes = 1, bool boltAction = false)
    {
        action = next;
        actionStart = Time.time;
        actionDuration = Mathf.Max(0.05f, seconds);
        actionStrokes = Mathf.Max(1, strokes);
        actionBolt = boltAction;
    }

    // The gun in hand has a magazine that comes out.
    public bool HeldMagazine => heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot && props[heldSlot] != null
        && props[heldSlot].grips != null && props[heldSlot].grips.HasMagazine;

    private HeldPose CurrentPose()
    {
        if (previewAction != HeldAction.None)
        {
            return HeldActionRules.Evaluate(previewAction, previewTime, previewStrokes, previewBolt, HeldMagazine);
        }

        if (!Application.isPlaying)
        {
            return default;
        }

        if (action == HeldAction.None)
        {
            float back = (Time.time - brokenAt) / HeldActionRules.BreakOffSeconds;
            return brokenAt >= 0f && back < 1f ? HeldPose.Lerp(brokenPose, default, HeldActionRules.Ease(back)) : default;
        }

        float t = (Time.time - actionStart) / actionDuration;

        if (t >= 1f)
        {
            action = HeldAction.None;
            return default;
        }

        return HeldActionRules.Evaluate(action, t, actionStrokes, actionBolt, HeldMagazine);
    }

    // Turns what is held about the right hand's grip (in the weapon's own
    // frame, or the body's for items), keeps the right hand on it or sends it
    // to the bolt, then puts the weapon back where the action has it (it is
    // a child of the hand, which may have left it).
    private void ApplyAction(HeldPose pose)
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;

        if (pose.IsRest || held == null || held.instance == null || !held.instance.activeSelf
            || rightHand == null || rightUpperArm == null || rightForearm == null)
        {
            return;
        }

        Transform w = held.instance.transform;
        WeaponVisuals.HandGrips g = held.grips;
        bool hasGrips = g != null && g.valid;
        bool weapon = held.stance == HeldStance.Rifle || held.stance == HeldStance.Pistol;
        Transform root = movementRoot != null ? movementRoot : transform;
        float scale = w.lossyScale.x;

        if (hasGrips)
        {
            pose = g.Canted(pose);
        }

        // A pistol hangs at his side: up in front of him to be loaded.
        if (hasGrips && held.stance == HeldStance.Pistol && pose.cant > 0f)
        {
            Transform hips = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 grip = w.position + w.rotation * (g.rightGrip * scale);
            Vector3 ready = (hips != null ? hips.position : root.position + Vector3.up) + root.rotation * PistolReady;
            Quaternion level = root.rotation * Quaternion.Euler(-12f, -28f, 0f) * Quaternion.Inverse(g.Frame(Quaternion.identity));
            Quaternion raise = Quaternion.Slerp(Quaternion.identity, level * Quaternion.Inverse(w.rotation), pose.cant);
            Vector3 raised = Vector3.Lerp(grip, ready, pose.cant);
            Vector3 hand = raised + raise * (rightHand.position - grip);
            Quaternion handTurn = raise * rightHand.rotation;
            Vector3 gun = raised + raise * (w.position - grip);
            Quaternion gunTurn = raise * w.rotation;
            SolveTwoBone(rightUpperArm, rightForearm, rightHand, hand, handTurn, 1f);
            w.SetPositionAndRotation(gun, gunTurn);
        }

        Quaternion frame = hasGrips && weapon ? g.Frame(w.rotation) : Quaternion.LookRotation(root.forward, Vector3.up);
        Vector3 pivot = hasGrips ? w.position + w.rotation * (g.rightGrip * scale) : rightHand.position;
        Quaternion local = Quaternion.AngleAxis(pose.yaw, Vector3.up)
            * Quaternion.AngleAxis(-pose.pitch, Vector3.right)
            * Quaternion.AngleAxis(-pose.roll, Vector3.forward);
        Quaternion bring = pose.level > 0f && weapon
            ? Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(root.forward, Vector3.up) * Quaternion.Inverse(frame), pose.level) : Quaternion.identity;
        Quaternion turn = bring * frame * local * Quaternion.Inverse(frame);
        Vector3 move = bring * frame * new Vector3(pose.x, pose.y, pose.z);

        Vector3 weaponPosition = pivot + move + turn * (w.position - pivot);
        Quaternion weaponRotation = turn * w.rotation;
        Vector3 handPosition = pivot + move + turn * (rightHand.position - pivot);
        Quaternion handRotation = turn * rightHand.rotation;

        if (hasGrips && g.bolt && pose.rightToBolt > 0.001f)
        {
            Vector3 atBolt = handPosition + weaponRotation * ((g.boltPoint - g.rightGrip) * scale)
                + turn * frame * GunParts.BoltShift(pose, g, scale, boltTravel);
            handPosition = Vector3.Lerp(handPosition, atBolt, pose.rightToBolt);
        }

        SolveTwoBone(rightUpperArm, rightForearm, rightHand, handPosition, handRotation, 1f);
        w.SetPositionAndRotation(weaponPosition, weaponRotation);
    }

    // Cooking: the throw clip held at full wind-up until the throw.
    private void HoldThrow()
    {
        if (animator == null || !animator.isActiveAndEnabled || upperLayer < 0)
        {
            return;
        }

        WeaponVisuals visuals = WeaponVisuals.Load();
        throwHeld = true;
        animator.CrossFade(ThrowId, 0.2f, upperLayer, visuals != null ? visuals.throwWindup : 0.35f);

        if (hasThrowSpeed)
        {
            animator.SetFloat(ThrowSpeedId, 0f);
        }
    }

    private Prop HeldGrenade => heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot && props[heldSlot] != null && props[heldSlot].grenade
        ? props[heldSlot] : null;

    private void ReleaseThrow()
    {
        throwHeld = false;

        if (animator != null && hasThrowSpeed)
        {
            animator.SetFloat(ThrowSpeedId, ThrowPace);
        }
    }

    // The grenade leaves the hand at the clip's release point and the next
    // one comes up when the throw is over.
    private void HideThrownGrenade()
    {
        Prop held = HeldGrenade;

        if (held == null || held.instance == null || upperLayer < 0 || animator == null || !Application.isPlaying)
        {
            thrownOut = false;
            return;
        }

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(upperLayer);
        WeaponVisuals visuals = WeaponVisuals.Load();
        bool thrown = !throwHeld && info.shortNameHash == ThrowId && info.normalizedTime >= (visuals != null ? visuals.throwRelease : 0.5f);

        if (thrown != thrownOut)
        {
            thrownOut = thrown;
            held.instance.SetActive(!thrown);

            if (!thrown)
            {
                StartAction(HeldAction.Draw, HeldActionRules.DrawSeconds);
            }
        }
    }

    // Two-bone IK: bends the elbow to the right reach, swings the upper arm
    // onto the target, keeps the elbow on the side it was animated on.
    public static void SolveTwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Quaternion targetRotation, float weight)
    {
        Vector3 start = end.position;
        Quaternion startRotation = end.rotation;
        target = Vector3.Lerp(start, target, weight);

        Vector3 a = upper.position;
        Vector3 elbowBefore = lower.position;
        float upperLength = Vector3.Distance(a, lower.position);
        float lowerLength = Vector3.Distance(lower.position, end.position);
        float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);

        Vector3 toShoulder = a - lower.position;
        Vector3 toHand = end.position - lower.position;
        Vector3 bendAxis = Vector3.Cross(toShoulder, toHand);

        if (bendAxis.sqrMagnitude < 1e-8f)
        {
            bendAxis = upper.right;
        }

        float current = Vector3.Angle(toShoulder, toHand);
        float cos = (upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength);
        float wanted = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
        lower.rotation = Quaternion.AngleAxis(wanted - current, bendAxis.normalized) * lower.rotation;

        upper.rotation = Quaternion.FromToRotation(end.position - a, target - a) * upper.rotation;

        // Swing the elbow back round the shoulder-hand line to where it was.
        Vector3 line = (target - a).normalized;
        Vector3 elbowNow = Vector3.ProjectOnPlane(lower.position - a, line);
        Vector3 elbowWas = Vector3.ProjectOnPlane(elbowBefore - a, line);

        if (elbowNow.sqrMagnitude > 1e-6f && elbowWas.sqrMagnitude > 1e-6f)
        {
            upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbowNow, elbowWas, line), line) * upper.rotation;
        }

        end.rotation = Quaternion.Slerp(startRotation, targetRotation, weight);
    }

    // Crouch: drop and lean the body, then pin the feet where the walk cycle
    // put them so the knees bend instead of the legs sinking into the ground.
    // IK applies to the final pose (all layers), so this runs once, on the
    // base layer, aiming or not.
    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null || Low < 0.001f)
        {
            return;
        }

        float w = Low;
        Transform root = movementRoot != null ? movementRoot : transform;
        Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;

        Vector3 leftFoot = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
        Vector3 rightFoot = animator.GetIKPosition(AvatarIKGoal.RightFoot);
        Quaternion leftFootRotation = animator.GetIKRotation(AvatarIKGoal.LeftFoot);
        Quaternion rightFootRotation = animator.GetIKRotation(AvatarIKGoal.RightFoot);

        animator.bodyPosition += Vector3.down * (crouchDrop * w) - forward * (0.08f * w);
        animator.bodyRotation = Quaternion.AngleAxis(crouchLean * w, root.right) * animator.bodyRotation;

        animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFoot);
        animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFoot);
        animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftFootRotation);
        animator.SetIKRotation(AvatarIKGoal.RightFoot, rightFootRotation);
        animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, w);
        animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, w);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, w);
        animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, w);

        // Knees forward.
        animator.SetIKHintPosition(AvatarIKHint.LeftKnee, leftFoot + forward * 0.6f + Vector3.up * 0.5f);
        animator.SetIKHintPosition(AvatarIKHint.RightKnee, rightFoot + forward * 0.6f + Vector3.up * 0.5f);
        animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, w);
        animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, w);
    }

    public float LastShotAt { get; private set; } = -99f;

    // A bolt action works its bolt after the shot, as the shooter sees it.
    public void PlayFire(bool boltAction = false, float cycleTime = 1f)
    {
        LastShotAt = Time.time;
        climbShotAt = Time.time;
        HandsOnRungs(false);
        Prop fired = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        if (!FromAbove(fired)) PlayUpper(Stance == HeldStance.Pistol ? "PistolShoot" : "Shoot", 0.05f);

        if (fired != null && fired.instance != null && fired.grips != null && fired.grips.valid && fired.grips.load)
        {
            GunParts.Of(fired.instance.transform, fired.grips).Shot();
        }

        if (boltAction)
        {
            pendingBolt = HeldAction.Bolt;
            pendingBoltAt = Time.time + HeldActionRules.BoltDelay;
            pendingBoltSeconds = HeldActionRules.BoltSeconds(cycleTime);
        }
        else if (heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot && props[heldSlot] != null
            && props[heldSlot].grips != null && props[heldSlot].grips.HasPump)
        {
            pendingBolt = HeldAction.Pump;
            pendingBoltAt = Time.time + HeldActionRules.PumpDelay;
            pendingBoltSeconds = HeldActionRules.PumpTakes(cycleTime);
        }
    }

    public void PlayReload(float seconds, int strokes, bool boltAction)
    {
        pendingBoltAt = -1f;
        StartAction(HeldAction.Reload, seconds, strokes, boltAction);
    }

    // Broken off: his hands go back from wherever they are.
    public void StopReload()
    {
        if (action == HeldAction.Reload)
        {
            brokenPose = CurrentPose();
            brokenAt = Time.time;
            action = HeldAction.None;
        }
    }

    private HeldPose brokenPose;
    private float brokenAt = -1f;

    public void PlayThrow()
    {
        if (throwHeld)
        {
            ReleaseThrow();
            return;
        }

        if (hasThrowSpeed && animator != null)
        {
            animator.SetFloat(ThrowSpeedId, ThrowPace);
        }

        // Not cooked (a supply box, a quick throw): it is already on its way, so
        // from the wind-up, not from the start of the clip a second earlier.
        if (animator != null && animator.isActiveAndEnabled && upperLayer >= 0)
        {
            WeaponVisuals visuals = WeaponVisuals.Load();
            animator.CrossFadeInFixedTime(ThrowId, 0.08f, upperLayer, (visuals != null ? visuals.throwWindup : 0.35f) * ThrowClipSeconds);
        }
    }

    // Strikes HeldActionRules.SwingHitSeconds from now, as the damage lands.
    public void PlaySwing()
    {
        pendingBoltAt = -1f;
        StartAction(HeldAction.Swing, HeldActionRules.SwingSeconds);
    }

    // Mask, bandage, revive (HeldActionRules.IsHands); None = he stopped.
    public void PlayHands(HeldAction task)
    {
        if (HeldActionRules.IsHands(task))
        {
            pendingBoltAt = -1f;
            StartAction(task, HeldActionRules.HandsSeconds(task));
            maskLeftOff = false;
        }
        else if (HeldActionRules.IsHands(action))
        {
            maskLeftOff = (Time.time - actionStart) / actionDuration < HeldActionRules.HandsDone - 0.05f;

            // Eases back from where it is.
            actionStart = Time.time - HeldActionRules.HandsStopAt(action, (Time.time - actionStart) / actionDuration) * actionDuration;
        }
    }

    private WornMask mask;
    private bool maskLeftOff; // brought down half way
    private Vector3 maskHand;
    private Quaternion maskHandTurn;
    private float maskAtFace;

    // The mask comes out of the pouch in his hand, and goes back into it.
    private void MoveMask()
    {
        bool preview = previewAction != HeldAction.None;
        HeldAction task = preview ? previewAction : Application.isPlaying ? action : HeldAction.None;

        if ((task != HeldAction.Mask && task != HeldAction.Unmask) || (maskLeftOff && !preview) || leftHand == null)
        {
            return;
        }

        if (mask == null)
        {
            mask = GetComponentInParent<WornMask>();

            if (mask == null || mask.mask == null)
            {
                return;
            }
        }

        float t = preview ? previewTime : (Time.time - actionStart) / actionDuration;
        HeldActionRules.MaskIs(task, t, out bool onFace, out bool inHand);
        Vector3 position = mask.FacePosition;
        Quaternion rotation = mask.FaceRotation;

        if (inHand)
        {
            // As it lies in the hand that is at his face, eased onto it.
            Quaternion back = Quaternion.Inverse(maskHandTurn);
            float home = maskAtFace * maskAtFace * maskAtFace;
            position = Vector3.Lerp(leftHand.position + leftHand.rotation * (back * (position - maskHand)), position, home);
            rotation = Quaternion.Slerp(leftHand.rotation * back * rotation, rotation, home);
        }

        mask.Show(onFace || inHand, position, rotation);
    }

    // The hands themselves, whatever he has in them.
    private void ApplyHands(HeldPose pose)
    {
        float left = Mathf.Max(pose.leftToFace, Mathf.Max(pose.wrap, pose.reach));
        bool masking = pose.leftToFace > 0f || (pose.leftToPouch > 0f && pose.leftToLoad <= 0f && pose.cant <= 0f);
        Transform neck = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
        Transform head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

        if (pose.toMouth > 0f && head != null && rightHand != null && rightUpperArm != null && rightForearm != null)
        {
            RaiseToLips(head, pose.toMouth);
            return;
        }

        if ((left <= 0f && !masking) || neck == null || head == null || leftUpperArm == null || leftForearm == null
            || leftHand == null || rightUpperArm == null || rightForearm == null || rightHand == null)
        {
            return;
        }

        Transform root = movementRoot != null ? movementRoot : transform;
        Vector3 position = leftHand.position;
        Quaternion rotation = leftHand.rotation;
        float around = pose.circle * Mathf.Deg2Rad;

        if (masking)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 pouch = hips.position + root.rotation * PouchFromHips;
            Quaternion pouchTurn = root.rotation * GunParts.LeftHandTurn(new Vector3(0.6f, -0.75f, 0.15f), Vector3.back);
            position = Vector3.Lerp(position, pouch, pose.leftToPouch);
            rotation = Quaternion.Slerp(rotation, pouchTurn, pose.leftToPouch);

            // Flat over the front of the mask, fingers up along the cheek.
            Quaternion facing = Quaternion.AngleAxis(PitchDegrees, root.right) * root.rotation;
            Vector3 face = head.position + facing * new Vector3(0.03f, 0.03f, 0.15f);
            Quaternion faceTurn = facing * GunParts.LeftHandTurn(new Vector3(0.55f, 0.8f, 0.1f), Vector3.back);
            position = Vector3.Lerp(position, face - faceTurn * GunParts.LeftHold, pose.leftToFace);
            rotation = Quaternion.Slerp(rotation, faceTurn, pose.leftToFace);
            left = Mathf.Max(pose.leftToPouch, pose.leftToFace);
            maskHand = face - faceTurn * GunParts.LeftHold;
            maskHandTurn = faceTurn;
            maskAtFace = pose.leftToFace;
            GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, position, rotation, left, left);
            return;
        }

        Quaternion look = root.rotation * Quaternion.Euler(Mathf.Clamp(PitchDegrees, -30f, 60f) * 0.7f, 0f, 0f);

        if (pose.wrap > 0f)
        {
            // His left forearm across his chest, the right hand round it.
            Quaternion across = root.rotation * GunParts.LeftHandTurn(new Vector3(0.95f, 0.15f, 0.2f), Vector3.back);
            GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, neck.position + root.rotation * new Vector3(0.02f, -0.26f, 0.3f), across, pose.wrap, pose.wrap);
            Vector3 arm = Vector3.Lerp(leftForearm.position, leftHand.position, 0.6f);
            Vector3 orbit = root.rotation * new Vector3(0f, Mathf.Cos(around), Mathf.Sin(around)) * 0.09f;
            Quaternion winding = root.rotation * GunParts.LeftHandTurn(new Vector3(-0.75f, 0f, 0.65f), new Vector3(-0.4f, -0.8f, -0.4f));
            SolveTwoBone(rightUpperArm, rightForearm, rightHand, arm + orbit - winding * RightHold, winding, pose.wrap);
            return;
        }

        // At the man in front of him: a hand, or both when nothing long is in them.
        Vector3 press = new Vector3(Mathf.Sin(around) * 0.03f, Mathf.Cos(around) * 0.04f, 0f);
        Quaternion leftTurn = look * GunParts.LeftHandTurn(new Vector3(0.35f, 0f, 0.95f), Vector3.down);
        GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, neck.position + look * (new Vector3(-0.08f, -0.24f, 0.5f) + press), leftTurn, pose.reach, pose.reach);

        if (pose.bothReach)
        {
            Quaternion rightTurn = look * GunParts.LeftHandTurn(new Vector3(-0.35f, 0f, 0.95f), Vector3.down);
            SolveTwoBone(rightUpperArm, rightForearm, rightHand, neck.position + look * (new Vector3(0.12f, -0.22f, 0.48f) - press), rightTurn, pose.reach);
        }
    }

    // From the wrist to the palm, in the right hand bone's frame.
    private static readonly Vector3 RightHold = new Vector3(-0.007f, 0.07f, 0.03f);

    private bool Swinging => previewAction == HeldAction.Swing || (Application.isPlaying && action == HeldAction.Swing);

    // From the neck, as he stands and looks (right, up, ahead).
    private static readonly Vector3 SwingUpHands = new Vector3(0.27f, 0.1f, 0.05f);
    private static readonly Vector3 SwingOverHands = new Vector3(0.1f, 0.26f, 0.42f);
    private static readonly Vector3 SwingDownHands = new Vector3(0f, -0.36f, 0.46f);
    private static readonly Vector3 SwingDownTool = new Vector3(-0.06f, -0.42f, 0.9f);

    // Shovel, pickaxe, axe: up over the right shoulder with both hands and down
    // in front of him, to where he looks (the ground when he digs).
    private void ApplySwing()
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        Transform neck = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;

        if (held == null || held.instance == null || !held.instance.activeSelf || neck == null || rightHand == null
            || rightUpperArm == null || rightForearm == null || leftUpperArm == null || leftForearm == null || leftHand == null)
        {
            return;
        }

        HeldActionRules.SwingAt(previewAction == HeldAction.Swing ? previewTime : (Time.time - actionStart) / actionDuration,
            out float up, out float down, out float back);
        float weight = up * (1f - back);
        Transform root = movementRoot != null ? movementRoot : transform;

        // His back goes with it.
        if (spineBones != null && spineBones.Length > 0)
        {
            Quaternion step = Quaternion.AngleAxis(Mathf.Lerp(16f, -14f, down) * weight / spineBones.Length, root.up)
                * Quaternion.AngleAxis(Mathf.Lerp(-10f, 24f, down) * weight / spineBones.Length, root.right);

            foreach (Transform bone in spineBones)
            {
                bone.rotation = step * bone.rotation;
            }
        }

        Transform tool = held.instance.transform;
        held.tool ??= ToolShape.Of(tool, held.grips, rightHand.position, held.edged, held.oneHanded);
        float scale = tool.lossyScale.x;
        Quaternion look = root.rotation * Quaternion.Euler(Mathf.Clamp(PitchDegrees, -60f, 60f) * 0.8f * down, 0f, 0f);
        ToolShape.Arc(SwingUpHands, SwingOverHands, SwingDownHands, SwingDownTool, down, out Vector3 hands, out Vector3 shaft);
        Vector3 grip = neck.position + look * hands;
        shaft = look * shaft;
        Quaternion wanted = held.tool.Turn(shaft, root.right, tool.rotation, held.swungAt != actionStart || up < 0.02f);
        held.swungAt = actionStart;
        Quaternion handRotation = wanted * Quaternion.Inverse(held.gripRotation);
        Vector3 toolPosition = grip - wanted * (held.tool.grip * scale);
        Vector3 wrist = toolPosition - handRotation * Vector3.Scale(held.gripPosition, rightHand.lossyScale);

        // The hand turns on the shaft so that the wrist stays straight (as far
        // as the shaft does not run along the forearm, where that means nothing).
        Vector3 shoulder = rightUpperArm.position;
        Vector3 elbow = Vector3.Lerp(shoulder, grip, 0.5f) + (root.right * 0.6f - root.up).normalized * 0.12f;
        Vector3 forearm = Vector3.ProjectOnPlane((grip - elbow).normalized, shaft);
        Vector3 fingers = Vector3.ProjectOnPlane(handRotation * Vector3.up, shaft);
        Quaternion eased = Quaternion.AngleAxis(Vector3.SignedAngle(fingers, forearm, shaft) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.4f, forearm.magnitude)), shaft);
        wrist = grip + eased * (wrist - grip);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, wrist, eased * handRotation, weight);
        Vector3 carried = tool.position + tool.rotation * (held.tool.grip * scale);
        Quaternion turned = Quaternion.Slerp(tool.rotation, wanted, weight);
        tool.SetPositionAndRotation(Vector3.Lerp(carried, grip, weight) - turned * (held.tool.grip * scale), turned);

        if (held.oneHanded)
        {
            return;
        }

        held.tool.LeftHand(tool, root.right, root.forward, out Vector3 left, out Quaternion leftRotation);
        GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, left, leftRotation, weight, weight);
    }

    private void PlayUpper(string state, float fade)
    {
        if (animator == null || !animator.isActiveAndEnabled || upperLayer < 0)
        {
            return;
        }

        animator.CrossFadeInFixedTime(state, fade, upperLayer, 0f);
    }

    // ---- What is carried ----

    // The class weapon (slot 1). Returns the new model so the caller can
    // dress it, or null.
    public GameObject SetPrimary(WeaponVisuals.WorldWeapon entry)
    {
        if (entry == null)
        {
            ClearProp(1);
            return null;
        }

        Prop prop = MakeProp(1, entry.model, entry.stance, entry.gripPosition, entry.gripEuler, entry.gripScale);

        if (prop == null)
        {
            return null;
        }

        prop.grips = entry.grips;
        prop.leftHand = entry.leftHand;
        prop.leftHandOnlyAiming = entry.leftHandOnlyAiming;
        prop.shoulder = entry.shoulder;
        prop.leftHandPosition = entry.leftHandPosition;
        prop.leftHandRotation = Quaternion.Euler(entry.leftHandEuler);
        prop.stow = entry.stow;
        prop.stowBone = entry.stowBone;
        prop.stowPosition = entry.stowPosition;
        prop.stowRotation = Quaternion.Euler(entry.stowEuler);
        prop.stowScale = entry.stowScale;
        PlaceProps();
        return prop.instance;
    }

    public GameObject HeldInstance(int slot)
    {
        return slot >= 1 && slot <= SoldierPoseRules.MaxSlot && props[slot] != null ? props[slot].instance : null;
    }

    // Where the left hand is pinned on the held weapon (world), if it is.
    public bool LeftHandTarget(out Vector3 position)
    {
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        position = default;

        if (held == null || held.instance == null || !held.leftHand || leftHandWeight < 0.01f)
        {
            return false;
        }

        position = WithinReach(held, held.instance.transform, held.instance.transform.TransformPoint(held.leftHandPosition));
        return true;
    }

    // Grenade (slot 2), shovel (3), equipment (4 and 5).
    public GameObject SetItem(int slot, WeaponVisuals.WorldItem entry)
    {
        if (entry == null)
        {
            ClearProp(slot);
            return null;
        }

        Prop prop = MakeProp(slot, entry.model, entry.stance, entry.gripPosition, entry.gripEuler, entry.gripScale);

        if (prop != null)
        {
            prop.grenade = entry.id != null && entry.id.StartsWith("Grenade.");
            prop.grips = entry.grips;
            prop.toEyes = entry.toEyes;
            prop.upright = entry.id == WeaponVisuals.Periscope;
            prop.edged = entry.Edged;
            prop.oneHanded = entry.OneHanded;
            prop.eyePoint = entry.eyePoint;
            prop.leftHand = entry.toEyes;
            prop.leftHandOnlyAiming = true;
            prop.leftHandPosition = entry.leftHandPosition;
            prop.leftHandRotation = Quaternion.Euler(entry.leftHandEuler);

            if (entry.sheath != null)
            {
                prop.stow = true;
                prop.stowBone = HumanBodyBones.Hips;
                prop.stowPosition = entry.stowPosition;
                prop.stowRotation = Quaternion.Euler(entry.stowEuler);
                prop.stowScale = entry.stowScale;
                prop.sheath = Instantiate(entry.sheath, animator.GetBoneTransform(HumanBodyBones.Hips));
                prop.sheath.transform.SetLocalPositionAndRotation(prop.stowPosition, prop.stowRotation);
                prop.sheath.transform.localScale = Vector3.one * prop.stowScale;
                SoldierKit.KeepVisible(prop.sheath);
            }
        }

        PlaceProps();
        return prop != null ? prop.instance : null;
    }

    private Prop MakeProp(int slot, GameObject model, HeldStance stance, Vector3 gripPosition, Vector3 gripEuler, float gripScale)
    {
        ClearProp(slot);

        if (model == null || animator == null || !animator.isHuman || rightHand == null)
        {
            return null;
        }

        GameObject instance = Instantiate(model, rightHand);
        instance.name = "Held" + slot + " " + model.name;
        SoldierKit.KeepVisible(instance);
        if (instance.TryGetComponent(out LensEyes lenses)) lenses.HeldBy(this);

        // Never let a prop stop bullets or shove the player.
        foreach (Collider propCollider in instance.GetComponentsInChildren<Collider>(true))
        {
            propCollider.enabled = false;
            Discard(propCollider);
        }

        foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
        {
            Discard(body);
        }

        var prop = new Prop
        {
            instance = instance,
            stance = stance,
            gripPosition = gripPosition,
            gripRotation = Quaternion.Euler(gripEuler),
            gripScale = gripScale
        };
        props[slot] = prop;
        return prop;
    }

    private void ClearProp(int slot)
    {
        if (props[slot] != null && props[slot].instance != null)
        {
            props[slot].instance.SetActive(false);
            Discard(props[slot].instance);
        }

        if (props[slot] != null && props[slot].sheath != null)
        {
            props[slot].sheath.SetActive(false);
            Discard(props[slot].sheath);
        }

        props[slot] = null;
    }

    // The held item in the right hand; the primary stowed if it is not held;
    // everything else away.
    private void PlaceProps()
    {
        for (int slot = 1; slot <= SoldierPoseRules.MaxSlot; slot++)
        {
            Prop prop = props[slot];

            if (prop == null || prop.instance == null)
            {
                continue;
            }

            GunParts.Settle(prop.instance);
            Transform t = prop.instance.transform;

            // In its sheath while the gun is on his back: it would be in his legs.
            if (slot == 1 && t.Find(Bayonet.Name) is Transform blade)
            {
                blade.gameObject.SetActive(heldSlot == 1 && !handsOnRungs);
            }

            if (prop.sheath != null)
            {
                prop.sheath.transform.localRotation = stowTurn * prop.stowRotation;
            }

            if (slot == heldSlot && !handsOnRungs)
            {
                t.SetParent(rightHand, false);
                t.SetLocalPositionAndRotation(prop.gripPosition, prop.gripRotation);
                t.localScale = Vector3.one * prop.gripScale;
                prop.instance.SetActive(true);
                continue;
            }

            Transform stowBone = prop.stow && animator != null ? animator.GetBoneTransform(prop.stowBone) : null;

            if (stowBone != null)
            {
                t.SetParent(stowBone, false);
                Vector3 over = prop.stowBone != HumanBodyBones.Hips ? Vector3.back * PackDepth : Vector3.zero;
                t.SetLocalPositionAndRotation(prop.stowPosition + over, prop.sheath != null ? stowTurn * prop.stowRotation : prop.stowRotation);
                t.localScale = Vector3.one * prop.stowScale;
                prop.instance.SetActive(true);
            }
            else
            {
                prop.instance.SetActive(false);
            }
        }
    }

    // The editor previews call these outside Play Mode, where Destroy is not allowed.
    private static void Discard(Object target)
    {
        if (Application.isPlaying)
        {
            Destroy(target);
        }
        else
        {
            DestroyImmediate(target);
        }
    }
}
