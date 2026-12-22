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
public class SoldierAnimationDriver : MonoBehaviour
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

                if (Application.isPlaying)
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
        public Vector3 leftHandPosition;
        public Quaternion leftHandRotation;
        public bool stow;
        public HumanBodyBones stowBone;
        public Vector3 stowPosition;
        public Quaternion stowRotation;
        public float stowScale;
        public bool toEyes;
        public Vector3 eyePoint;
    }

    private readonly Prop[] props = new Prop[SoldierPoseRules.MaxSlot + 1]; // by slot, 1-5
    private int heldSlot = 1;

    // How much further back a slung gun hangs, over a pack (SoldierKit).
    public float PackDepth { get; set; }

    private PlayerNetworkHealth health;
    private PlayerNetworkSetup setup;
    private Vector3 lastPosition;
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
    private bool throwHeld, thrownOut, hasThrowSpeed;
    private HeldAction previewAction;
    private float previewTime;
    private int previewStrokes = 1;
    private bool previewBolt;

    private static readonly int MoveXId = Animator.StringToHash("MoveX");
    private static readonly int MoveZId = Animator.StringToHash("MoveZ");
    private static readonly int AimId = Animator.StringToHash("Aim");
    private static readonly int StanceId = Animator.StringToHash("Stance");
    private static readonly int ThrowId = Animator.StringToHash("Throw");
    private static readonly int SwingId = Animator.StringToHash("Swing");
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

    // A flinch of the back and head; the hands stay on what they hold.
    public void PlayHit()
    {
        if (Fallen || hitLayer < 0 || animator == null || !animator.isActiveAndEnabled || Time.time < nextHit)
        {
            return;
        }

        nextHit = Time.time + HitInterval;
        animator.CrossFadeInFixedTime(HitIds[Random.Range(0, HitIds.Length)], 0.04f, hitLayer, 0f);
    }

    private void UpdateFall()
    {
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
        hasLastPosition = true;

        Quaternion yaw = Quaternion.Euler(0f, movementRoot.eulerAngles.y, 0f);
        Vector3 local = Quaternion.Inverse(yaw) * velocity;

        if (local.sqrMagnitude < 0.04f)
        {
            local = Vector3.zero;
        }

        animator.SetFloat(MoveXId, local.x, moveDamp, dt);
        animator.SetFloat(MoveZId, local.z, moveDamp, dt);

        ushort pose = poseSource != null ? poseSource() : setup != null ? setup.PoseBits : (ushort)0;
        HeldSlot = SoldierPoseRules.HeldSlot(pose);
        Sprinting = SoldierPoseRules.IsSprinting(pose);
        Aiming = SoldierPoseRules.IsAiming(pose);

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
                StartAction(HeldAction.Bolt, pendingBoltSeconds);
            }
        }

        // The garrison's men are told when by their own view.
        if (poseSource == null)
        {
            LookAbout(AtEase(local), PlayerLookDegrees);
        }

        ApplyToAnimator(dt);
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
        animator.SetBool(AimId, Aiming && canAim && !Sprinting);

        float k = dt > 0f ? 1f - Mathf.Exp(-layerBlendSpeed * dt) : 1f;
        holdWeight = Mathf.Lerp(holdWeight, stance == HeldStance.Rifle ? 1f : 0f, k);
        rightGripWeight = Mathf.Lerp(rightGripWeight, stance == HeldStance.Rifle ? 0f : 1f, k);

        if (holdLayer >= 0)
        {
            animator.SetLayerWeight(holdLayer, holdWeight);
        }

        if (rightGripLayer >= 0)
        {
            animator.SetLayerWeight(rightGripLayer, rightGripWeight);
        }

        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;
        bool busy = upperLayer >= 0 && (InUpperState(ThrowId) || InUpperState(SwingId));
        bool looking = held != null && held.toEyes && Aiming && !Sprinting && !busy;
        eyeWeight = Mathf.Lerp(eyeWeight, looking ? 1f : 0f, dt > 0f ? 1f - Mathf.Exp(-10f * dt) : 1f);
        bool wantLeft = held != null && held.leftHand && !busy && (!held.leftHandOnlyAiming || animator.GetBool(AimId) || looking);
        leftHandWeight = Mathf.Lerp(leftHandWeight, wantLeft ? 1f : 0f, dt > 0f ? 1f - Mathf.Exp(-12f * dt) : 1f);

        // Left fingers close round the fore-end whenever the hand is on it.
        if (leftGripLayer >= 0)
        {
            animator.SetLayerWeight(leftGripLayer, leftHandWeight);
        }
    }

    private bool InUpperState(int stateHash)
    {
        return animator.GetCurrentAnimatorStateInfo(upperLayer).shortNameHash == stateHash
            || (animator.IsInTransition(upperLayer) && animator.GetNextAnimatorStateInfo(upperLayer).shortNameHash == stateHash);
    }

    private void LateUpdate()
    {
        if (Application.isPlaying)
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
            }

            ApplyPitch();
            return;
        }

        GroundFeet();
        ApplyPitch();
        ApplyLook();
        HeldPose pose = CurrentPose();
        HideThrownGrenade();
        ApplyAction(pose);
        RaiseToEyes();
        PlaceLeftHand(pose);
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

    // Binoculars: the right hand brings them up so the eyepieces are at his
    // eyes, looking where he looks; the left hand then takes its own side.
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
        Quaternion look = Quaternion.AngleAxis(PitchDegrees, root.right) * Quaternion.LookRotation(root.forward, Vector3.up);
        Vector3 eyes = head.position + look * EyesFromHead;
        Vector3 itemPosition = eyes - look * (held.eyePoint * held.instance.transform.lossyScale.x);
        Quaternion handRotation = look * Quaternion.Inverse(held.gripRotation);
        Vector3 handPosition = itemPosition - handRotation * (held.gripPosition * rightHand.lossyScale.x);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, handPosition, handRotation, eyeWeight);
    }

    // Just in front of the eyes, from the head bone, looking straight ahead.
    private static readonly Vector3 EyesFromHead = new Vector3(0f, 0.08f, 0.1f);

    // Bends the spine after the animation is written, so the weapon, head and
    // hitboxes all follow where the player looks. The chest is brought back
    // up from the crouch lean, so a crouched soldier still aims level.
    private void ApplyPitch()
    {
        float bend = PitchDegrees * pitchShare - crouchLean * CrouchWeight;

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

        float speed = free ? LookSpeed : LookSpeed * 4f;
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

        if (g != null && g.valid && g.load && pose.leftToLoad > 0.001f)
        {
            float scale = Mathf.Max(1e-4f, weapon.lossyScale.x);
            Vector3 point = g.loadPoint + g.loadPush.normalized * (loadTravel / scale * pose.loadPush);
            WeaponVisuals.HandGrips.Hand(point, g.loadOffset, g.loadEuler, weapon.position, weapon.rotation, scale,
                out Vector3 loadPosition, out Quaternion loadRotation);
            target = Vector3.Lerp(target, loadPosition, pose.leftToLoad);
            targetRotation = Quaternion.Slerp(targetRotation, loadRotation, pose.leftToLoad);
            weight = Mathf.Max(weight, pose.leftToLoad);
        }

        if (weight < 0.01f)
        {
            return;
        }

        SolveTwoBone(leftUpperArm, leftForearm, leftHand, target, targetRotation, weight);
    }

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

    private HeldPose CurrentPose()
    {
        if (previewAction != HeldAction.None)
        {
            return HeldActionRules.Evaluate(previewAction, previewTime, previewStrokes, previewBolt);
        }

        if (!Application.isPlaying || action == HeldAction.None)
        {
            return default;
        }

        float t = (Time.time - actionStart) / actionDuration;

        if (t >= 1f)
        {
            action = HeldAction.None;
            return default;
        }

        return HeldActionRules.Evaluate(action, t, actionStrokes, actionBolt);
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

        Quaternion frame = hasGrips && weapon ? g.Frame(w.rotation) : Quaternion.LookRotation(root.forward, Vector3.up);
        Vector3 pivot = hasGrips ? w.position + w.rotation * (g.rightGrip * scale) : rightHand.position;
        Quaternion local = Quaternion.AngleAxis(pose.yaw, Vector3.up)
            * Quaternion.AngleAxis(-pose.pitch, Vector3.right)
            * Quaternion.AngleAxis(-pose.roll, Vector3.forward);
        Quaternion turn = frame * local * Quaternion.Inverse(frame);
        Vector3 move = frame * new Vector3(pose.x, pose.y, pose.z);

        Vector3 weaponPosition = pivot + move + turn * (w.position - pivot);
        Quaternion weaponRotation = turn * w.rotation;
        Vector3 handPosition = pivot + move + turn * (rightHand.position - pivot);
        Quaternion handRotation = turn * rightHand.rotation;

        if (hasGrips && g.bolt && pose.rightToBolt > 0.001f)
        {
            Vector3 atBolt = handPosition + weaponRotation * ((g.boltPoint - g.rightGrip) * scale)
                + turn * frame * (new Vector3(0.012f, 0.035f, 0f) * pose.boltLift + new Vector3(0f, 0f, -boltTravel) * pose.boltPull);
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
            animator.SetFloat(ThrowSpeedId, 1f);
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
        if (layerIndex != 0 || animator == null || CrouchWeight < 0.001f)
        {
            return;
        }

        float w = CrouchWeight;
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

    // A bolt action works its bolt after the shot, as the shooter sees it.
    public void PlayFire(bool boltAction = false, float cycleTime = 1f)
    {
        PlayUpper(Stance == HeldStance.Pistol ? "PistolShoot" : "Shoot", 0.05f);

        if (boltAction)
        {
            pendingBoltAt = Time.time + HeldActionRules.BoltDelay;
            pendingBoltSeconds = HeldActionRules.BoltSeconds(cycleTime);
        }
    }

    public void PlayReload(float seconds, int strokes, bool boltAction)
    {
        pendingBoltAt = -1f;
        StartAction(HeldAction.Reload, seconds, strokes, boltAction);
    }

    public void PlayThrow()
    {
        if (throwHeld)
        {
            ReleaseThrow();
            return;
        }

        if (hasThrowSpeed && animator != null)
        {
            animator.SetFloat(ThrowSpeedId, 1f);
        }

        PlayUpper("Throw", 0.1f);
    }

    // Strikes HeldActionRules.SwingHitSeconds from now, as the damage lands.
    public void PlaySwing()
    {
        if (animator != null && animator.isActiveAndEnabled && upperLayer >= 0)
        {
            animator.CrossFade(SwingId, 0.08f, upperLayer, HeldActionRules.SwingClipStart);
        }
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

        position = held.instance.transform.TransformPoint(held.leftHandPosition);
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
            prop.eyePoint = entry.eyePoint;
            prop.leftHand = entry.toEyes;
            prop.leftHandOnlyAiming = true;
            prop.leftHandPosition = entry.leftHandPosition;
            prop.leftHandRotation = Quaternion.Euler(entry.leftHandEuler);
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

            Transform t = prop.instance.transform;

            if (slot == heldSlot)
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
                t.SetLocalPositionAndRotation(prop.stowPosition + over, prop.stowRotation);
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
