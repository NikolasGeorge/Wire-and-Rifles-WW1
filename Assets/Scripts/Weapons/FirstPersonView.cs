using UnityEngine;
using UnityEngine.Rendering;
using HeldStance = WeaponVisuals.HeldStance;

// The local player's first-person view: hands, and how what they hold moves.
// - Arms: an arms-only copy of the team's soldier (WeaponVisuals.alliedArms /
//   centralArms, built by Tools > Wire and Warfare > Set Up Soldier
//   Animations) under the camera. The soldier animator gives the elbows and
//   closed fingers; two-bone IK then puts the hands on the grips of whatever
//   is in hand (WeaponVisuals.HandGrips): the right hand on the wrist or
//   pistol grip, the left on the fore-end, the bolt or the loading point when
//   an action calls for it.
// - Motion: walk/sprint bob, look sway, a dip on landing, breathing, and the
//   shared actions (HeldActionRules: bolt, reload, draw, swing, cook, throw)
//   turn the ViewMotion root that carries the weapon holder and held items.
//   Other players see the same actions on the soldier
//   (SoldierAnimationDriver).
// Added to the owner's player by PlayerNetworkSetup; not on headless or bot
// processes.
[DefaultExecutionOrder(200)]
public partial class FirstPersonView : MonoBehaviour
{
    [Header("Walk bob")]
    [Tooltip("Metres a step: as his footsteps sound (FootstepAudio.strideLength).")]
    public float stepLength = 2.4f;
    public float bobHeight = 0.011f;
    public float bobSide = 0.009f;
    public float bobRollDegrees = 0.8f;
    public float sprintBobScale = 1.6f;

    [Tooltip("Share of bob and sway left while aiming.")]
    [Range(0f, 1f)] public float aimMotionShare = 0.1f;

    [Header("Look sway")]
    [Tooltip("Degrees the weapon lags per degree/second of turning.")]
    public float swayDegreesPerTurn = 0.01f;
    public float swayMaxDegrees = 4f;
    [Tooltip("Metres the weapon lags per degree/second of turning.")]
    public float swayShiftPerTurn = 0.00012f;
    public float swayMaxShift = 0.025f;
    [Tooltip("How quickly it follows, and how soon it is at rest: under 1 it swings a little past.")]
    public float swayFrequency = 15f;
    [Range(0.3f, 0.95f)] public float swayDamping = 0.6f;

    [Header("Setting off and stopping")]
    [Tooltip("Metres the weapon is left behind (or carried on) per metre/second he has just gained or lost.")]
    public float lagPerSpeed = 0.007f;
    public float lagMost = 0.03f;
    [Tooltip("Degrees it tips over at a walk sideways.")]
    public float leanDegrees = 1.3f;
    [Tooltip("Metres and degrees it goes down with every step.")]
    public float stepDrop = 0.005f;
    public float stepNod = 0.45f;

    [Header("Landing")]
    public float landDipPerSpeed = 0.011f;
    public float landMaxDip = 0.06f;

    [Header("Running and climbing")]
    [Tooltip("The gun carried across him while he sprints, and low while he goes up or down a ladder. 1 = all the way, 0 = held as ever.")]
    [Range(0f, 1f)] public float carried = 1f;

    [Header("Bolt and reload")]
    [Tooltip("How far the bolt handle comes back (m).")]
    public float boltTravel = 0.085f;
    [Tooltip("How far the left hand presses a round or magazine in (m).")]
    public float loadTravel = 0.03f;
    [Tooltip("Share of the bolt's weapon motion kept while aiming.")]
    [Range(0f, 1f)] public float aimedBoltMotion = 0.35f;

    public Transform MotionRoot { get; private set; }

    // The arms rig and its bones.
    public sealed class Arms
    {
        public GameObject root;
        public Animator animator;
        public Renderer[] renderers;
        public Transform rightUpper, rightLower, rightHand, leftUpper, leftLower, leftHand;
        private Vector3 rightLowerScale = Vector3.one, leftLowerScale = Vector3.one;
        private int holdLayer = -1, leftGripLayer = -1, rightGripLayer = -1;
        private bool shown = true;

        private static readonly int AimId = Animator.StringToHash("Aim");
        private static readonly int StanceId = Animator.StringToHash("Stance");

        public static Arms Create(GameObject prefab, Transform parent, Vector3 localPosition)
        {
            if (prefab == null || parent == null)
            {
                return null;
            }

            GameObject root = Instantiate(prefab, parent);
            root.name = "FirstPersonArms";
            root.transform.SetLocalPositionAndRotation(localPosition, Quaternion.identity);
            Vector3 parentScale = parent.lossyScale;
            root.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, parentScale.x), 1f / Mathf.Max(1e-4f, parentScale.y), 1f / Mathf.Max(1e-4f, parentScale.z));
            return Wrap(root);
        }

        // Also used by the editor previews on a rig they placed themselves.
        public static Arms Wrap(GameObject root)
        {
            Animator animator = root.GetComponentInChildren<Animator>(true);

            if (animator == null || !animator.isHuman)
            {
                if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
                return null;
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var arms = new Arms
            {
                root = root,
                animator = animator,
                renderers = root.GetComponentsInChildren<Renderer>(true),
                rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand),
                leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand)
            };

            if (arms.leftUpper != null) arms.leftShoulder = arms.leftUpper.localPosition;
            if (arms.rightLower != null) arms.rightLowerScale = arms.rightLower.localScale;
            if (arms.leftLower != null) arms.leftLowerScale = arms.leftLower.localScale;

            if (animator.runtimeAnimatorController != null)
            {
                arms.holdLayer = animator.GetLayerIndex("Hold");
                arms.leftGripLayer = animator.GetLayerIndex("LeftGrip");
                arms.rightGripLayer = animator.GetLayerIndex("RightGrip");
            }

            foreach (Renderer armRenderer in arms.renderers)
            {
                armRenderer.shadowCastingMode = ShadowCastingMode.Off;

                if (armRenderer is SkinnedMeshRenderer skin)
                {
                    skin.updateWhenOffscreen = true;
                }
            }

            return arms;
        }

        // Arms raised as in the rifle or pistol aim (gives the elbows), the
        // fingers closed on what they hold.
        public void SetStance(HeldStance stance, float leftGrip)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            bool rifle = stance == HeldStance.Rifle;
            animator.SetInteger(StanceId, (int)(stance == HeldStance.Pistol ? HeldStance.Pistol : HeldStance.Rifle));
            animator.SetBool(AimId, true);

            if (holdLayer >= 0) animator.SetLayerWeight(holdLayer, rifle ? 1f : 0f);
            if (rightGripLayer >= 0) animator.SetLayerWeight(rightGripLayer, rifle ? 0f : 1f);
            if (leftGripLayer >= 0) animator.SetLayerWeight(leftGripLayer, leftGrip);
        }

        // A hand with its fingers pointing one way and its palm another.
        public Quaternion HandTurn(bool right, Vector3 fingers, Vector3 palm)
        {
            Transform hand = right ? rightHand : leftHand;
            Transform middle = animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            Transform index = animator.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            Transform little = animator.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);

            if (middle == null || index == null || little == null)
            {
                return hand.rotation;
            }

            Vector3 along = middle.position - hand.position;
            Vector3 across = index.position - little.position;
            Vector3 inner = right ? Vector3.Cross(along, across) : Vector3.Cross(across, along);
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers), fingers)
                * Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(inner, along), along)) * hand.rotation;
        }

        public void Show(bool show)
        {
            if (show == shown)
            {
                return;
            }

            shown = show;

            foreach (Renderer armRenderer in renderers)
            {
                if (armRenderer != null)
                {
                    armRenderer.enabled = show;
                }
            }
        }

        private Vector3 leftShoulder;

        // His left shoulder out of its place by so much, for a hold from above.
        public void ShiftLeft(Vector3 by)
        {
            leftUpper.localPosition = leftShoulder;
            leftUpper.position += by;
        }

        // Shrinks a forearm (and the hand on it) into the elbow, or restores it.
        public void Fold(bool right, bool fold)
        {
            Transform lower = right ? rightLower : leftLower;

            if (lower != null)
            {
                lower.localScale = fold ? Vector3.one * 0.001f : (right ? rightLowerScale : leftLowerScale);
            }
        }

        public bool Complete => rightUpper != null && rightLower != null && rightHand != null
            && leftUpper != null && leftLower != null && leftHand != null;
    }

    // What is in hand and where the hands go on it.
    public struct Held
    {
        public Transform model;
        public WeaponVisuals.HandGrips grips;
        public HeldStance stance;
        public bool weapon; // actions turn about its barrel, not the view
        public bool edged;  // axe, pickaxe, sword: strikes with the edge
        public bool oneHanded; // the sword: the left hand stays out of it
    }

    private Camera view;
    private PlayerController controller;
    private CharacterController body;
    private BoltActionRifle rifle;
    private PlayerItemSlots slots;
    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private PlayerTeam playerTeam;
    private WeaponVisuals visuals;

    private Arms arms;
    private Team armsTeam = Team.Neutral;

    // Shared actions.
    private HeldAction action;
    private float actionStart, actionDuration = 1f;
    private int actionStrokes = 1;
    private bool actionBolt;
    private float pendingBoltAt = -1f, pendingBoltSeconds;
    private HeldAction pendingBolt = HeldAction.Bolt; // or the pump
    private float cookWeight;
    private Renderer[] hiddenForThrow;

    // Motion state.
    private float bobPhase, bobWeight, aimBlend;
    private float lastYaw, lastPitch;
    private bool hasLastLook;
    private Spring swayAcross, swayUp, swayPitch, swayYaw, swayRoll, lagAcross, lagAlong, stepDown;
    private Vector3 usualSpeed; // his speed as the gun has got used to it
    private float sprintShare;
    private bool wasGrounded = true;
    private float airSpeed, landOffset, landVelocity;

    private void Start()
    {
        view = GetComponentInChildren<Camera>(true);
        controller = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
        rifle = GetComponentInChildren<BoltActionRifle>(true);
        slots = GetComponent<PlayerItemSlots>();
        setup = GetComponent<PlayerNetworkSetup>();
        health = GetComponent<PlayerNetworkHealth>();
        playerTeam = GetComponent<PlayerTeam>();
        visuals = WeaponVisuals.Load();
        EnsureMotionRoot();
        PlayDraw();
    }

    private void OnDestroy()
    {
        if (arms != null && arms.root != null)
        {
            Destroy(arms.root);
        }
    }

    // The weapon holder (and the default muzzle point) move under a root that
    // the motion turns, so every child keeps its own pose relative to the
    // camera.
    private void EnsureMotionRoot()
    {
        if (MotionRoot != null || view == null)
        {
            return;
        }

        MotionRoot = new GameObject("ViewMotion").transform;
        MotionRoot.SetParent(view.transform, false);

        if (rifle != null && rifle.weaponHolder != null && rifle.weaponHolder.parent == view.transform)
        {
            rifle.weaponHolder.SetParent(MotionRoot, false);
        }

        if (rifle != null && rifle.muzzlePoint != null && rifle.muzzlePoint.parent == view.transform)
        {
            rifle.muzzlePoint.SetParent(MotionRoot, false);
        }
    }

    // ---- Actions (also played on the soldier other players see) ----

    public void PlayDraw()
    {
        StartAction(HeldAction.Draw, HeldActionRules.DrawSeconds);
        pendingBoltAt = -1f;
    }

    public void PlayBolt(float cycleTime)
    {
        pendingBolt = HeldAction.Bolt;
        pendingBoltAt = Time.time + HeldActionRules.BoltDelay;
        pendingBoltSeconds = HeldActionRules.BoltSeconds(cycleTime);
    }

    // What the shot itself moves on the gun.
    public void PlayShot()
    {
        if (ResolveHeld(out Held held) && held.weapon && held.grips != null && held.grips.valid)
        {
            GunParts.Of(held.model, held.grips).Shot();
        }
    }

    // After a shot with a gun that has one.
    public void PlayPump(float interval)
    {
        if (ResolveHeld(out Held held) && held.grips != null && held.grips.HasPump)
        {
            pendingBolt = HeldAction.Pump;
            pendingBoltAt = Time.time + HeldActionRules.PumpDelay;
            pendingBoltSeconds = HeldActionRules.PumpTakes(interval);
        }
    }

    public void PlayReload(float seconds, int strokes, bool boltAction)
    {
        pendingBoltAt = -1f;
        StartAction(HeldAction.Reload, seconds, strokes, boltAction);
        SoldierTracks.NoteReload(setup, seconds, strokes, boltAction);
    }

    // Broken off: his hands go back from wherever they are.
    public void StopReload()
    {
        if (action == HeldAction.Reload)
        {
            brokenPose = CurrentPose();
            brokenAt = Time.time;
            action = HeldAction.None;
            SoldierTracks.NoteReloadStopped(setup);
        }
    }

    private HeldPose brokenPose;
    private float brokenAt = -1f;

    // At work on a mate, a blueprint: no hand free to load.
    public bool HandsAtWork => HeldActionRules.IsHands(action);

    // fromBelow: it was not in his hands yet (the melee key).
    public void PlaySwing(bool fromBelow = false)
    {
        StartAction(HeldAction.Swing, HeldActionRules.SwingSeconds);
        broughtUpAt = fromBelow ? Time.time : -9f;
        SoldierTracks.NoteSwing(setup);
    }

    // Bandage and revive (the gas mask takes the whole view down instead).
    public void PlayHands(HeldAction task)
    {
        if (HeldActionRules.IsHands(task))
        {
            StartAction(task, HeldActionRules.HandsSeconds(task));
        }
        else if (HeldActionRules.IsHands(action))
        {
            actionStart = Time.time - HeldActionRules.HandsStopAt(action, (Time.time - actionStart) / actionDuration) * actionDuration;
        }
    }

    private float throwFrom; // how far it was wound up as he let go

    public void PlayThrow()
    {
        throwFrom = cookWeight;
        StartAction(HeldAction.Throw, HeldActionRules.ThrowSeconds);
        SoldierTracks.NoteThrow(setup);
    }

    private void StartAction(HeldAction next, float seconds, int strokes = 1, bool boltAction = false)
    {
        action = next;
        actionStart = Time.time;
        actionDuration = Mathf.Max(0.05f, seconds);
        actionStrokes = Mathf.Max(1, strokes);
        actionBolt = boltAction;
    }

    private void UpdateActions(float dt)
    {
        if (pendingBoltAt > 0f && Time.time >= pendingBoltAt && action != HeldAction.Reload && action != HeldAction.Draw)
        {
            pendingBoltAt = -1f;
            StartAction(pendingBolt, pendingBoltSeconds);
        }

        if (action != HeldAction.None)
        {
            float t = (Time.time - actionStart) / actionDuration;

            // Cut short without a word: whatever it was, he is not at it any more.
            if (action == HeldAction.Reload && rifle != null && !rifle.IsReloading && t < 0.85f)
            {
                StopReload();
            }
            else if (t >= 1f)
            {
                if (action == HeldAction.Throw)
                {
                    PlayDraw();
                }
                else
                {
                    action = HeldAction.None;
                }
            }
        }

        bool cooking = slots != null && slots.IsCooking;
        cookWeight = Mathf.MoveTowards(cookWeight, cooking && action == HeldAction.None ? 1f : 0f, dt / 0.25f);
    }

    private bool heldMagazine; // the gun in hand has one that comes out

    public HeldPose CurrentPose()
    {
        HeldPose pose;

        if (action == HeldAction.None)
        {
            pose = HeldPose.Lerp(default, HeldActionRules.Cook, HeldActionRules.Ease(cookWeight));
            float back = (Time.time - brokenAt) / HeldActionRules.BreakOffSeconds;

            if (brokenAt >= 0f && back < 1f)
            {
                pose = HeldPose.Lerp(brokenPose, pose, HeldActionRules.Ease(back));
            }
        }
        else
        {
            float t = (Time.time - actionStart) / actionDuration;
            pose = HeldActionRules.Evaluate(action, t, actionStrokes, actionBolt, heldMagazine);

            if (action == HeldAction.Throw && throwFrom < 1f && t < HeldActionRules.ThrowRelease)
            {
                pose = HeldPose.Lerp(HeldPose.Lerp(default, HeldActionRules.Cook, HeldActionRules.Ease(throwFrom)), pose,
                    HeldActionRules.Ease(t / HeldActionRules.ThrowRelease));
            }
        }

        // Working the bolt while aimed keeps the sights roughly on.
        if ((action == HeldAction.Bolt || action == HeldAction.Pump) && aimBlend > 0f)
        {
            pose = HeldPose.Lerp(pose, HeldPose.Scaled(pose, aimedBoltMotion), aimBlend); // the hands do all of it
        }

        return pose;
    }

    // ---- Every frame ----

    private void Update()
    {
        if (arms != null && ResolveHeld(out Held held))
        {
            HeldPose pose = CurrentPose();

            if (climbing > 0.5f && carried > 0.5f || TryGetMask(out GasMask mask) && mask.Moment.Hands > 0.5f)
            {
                arms.SetStance(HeldStance.Kit, 1f); // the fingers of both round the mask, or the rungs
            }
            else
            {
                float left = held.grips != null && held.grips.leftHand ? 1f : Mathf.Max(held.oneHanded ? 0f : pose.swing, Mathf.Max(pose.leftToLoad, pose.leftToPouch));
                arms.SetStance(held.stance, left * (1f - vaulting * carried));
            }
        }
    }

    private const float BroughtUpIn = 0.14f;
    private float broughtUpAt = -9f;
    private float fallen;
    private Transform maskInHands;

    // Being put on or taken off.
    private bool TryGetMask(out GasMask mask)
    {
        mask = GasMask.Local;
        return mask != null && mask.gameObject == gameObject && mask.Changing;
    }

    private void LateUpdate()
    {
        EnsureMotionRoot();

        if (MotionRoot == null)
        {
            return;
        }

        float dt = Time.deltaTime;
        bool alive = health == null || health.State == PlayerLifeState.Alive;
        aimBlend = rifle != null && rifle.enabled ? rifle.AimBlend : 0f;

        UpdateActions(dt);
        bool hasHeld = ResolveHeld(out Held held);
        heldMagazine = hasHeld && held.grips != null && held.grips.HasMagazine;
        HeldPose pose = CurrentPose();

        if (hasHeld && held.grips != null)
        {
            pose = held.grips.Canted(pose);
        }


        UpdateBodyMotion(dt, out Vector3 bobShift, out Vector3 bobAngles);
        UpdateCarry(dt, hasHeld ? held.stance : HeldStance.Rifle);
        Carry(hasHeld ? held.stance : HeldStance.Rifle, HeldActionRules.Ease(running) * carried, HeldActionRules.Ease(climbing) * carried, out Vector3 carryShift, out Vector3 carryAngles);
        carryShift += VaultShift * (HeldActionRules.Ease(vaulting) * carried);
        carryAngles += VaultAngles * (HeldActionRules.Ease(vaulting) * carried);
        bobShift += carryShift + (ChargeShift + Vector3.forward * pose.z) * pose.level;
        bobAngles += carryAngles + ChargeAngles * pose.level;

        bobShift += Vector3.down * (0.4f * HeldActionRules.Ease(1f - Mathf.Clamp01((Time.time - broughtUpAt) / BroughtUpIn)));

        // Down out of the way while he puts his gas mask on or takes it off.
        // And for good when he is brought down: the gun does not float there
        // without his hands.
        float lowered = GasMask.Local != null && GasMask.Local.gameObject == gameObject ? GasMask.Local.Lowered : 0f;
        fallen = Mathf.MoveTowards(fallen, alive ? 0f : 1f, dt * 4f);
        lowered = Mathf.Max(lowered, HeldActionRules.Ease(fallen) * 1.6f);
        bobShift += Vector3.down * (0.5f * lowered);
        bobAngles.x -= 35f * lowered;
        PlaceMotionRoot(MotionRoot, hasHeld ? held : default, pose, bobShift, bobAngles);
        HideThrown(held, hasHeld && pose.released);

        EnsureArms();

        if (arms == null)
        {
            return;
        }

        bool show = (alive || fallen < 1f) && hasHeld && held.grips != null && held.grips.valid && Visible(held.model) && !pose.released;
        bool masking = alive && TryGetMask(out GasMask _);
        MaskMoment moment = masking ? GasMask.Local.Moment : default;
        arms.Show(show || moment.Hands > 0f);

        if (show && held.weapon)
        {
            GunParts.Of(held.model, held.grips).Legs = held.grips.fromAbove ? 0f : aimBlend;
        }

        if (show)
        {
            PoseArms(arms, held, pose, view.transform, boltTravel, loadTravel);
            PoseClimb();
        }

        if (moment.Hands > 0f && maskInHands == null)
        {
            maskInHands = SoldierKit.MaskInHands(armsTeam, view.transform);
        }

        if (maskInHands != null)
        {
            if (maskInHands.gameObject.activeSelf != moment.InHands)
            {
                maskInHands.gameObject.SetActive(moment.InHands);
            }

            if (moment.Hands > 0f)
            {
                PoseMask(arms, maskInHands, moment, view.transform);
            }
        }
    }

    // The gas mask in both hands: face up at his belt, then up and over his
    // face (shared with the editor preview). The hands come from where the gun
    // has them.
    public static void PoseMask(Arms arms, Transform mask, MaskMoment moment, Transform camera)
    {
        float up = moment.Raised;
        Vector3 at = Vector3.Lerp(Vector3.Lerp(MaskLow, MaskHalfWay, up), Vector3.Lerp(MaskHalfWay, MaskAtFace, up), up);
        mask.SetPositionAndRotation(camera.TransformPoint(at), camera.rotation * Quaternion.Euler(-105f * (1f - up * up), 0f, 0f));
        arms.Fold(true, false);
        arms.Fold(false, false);

        foreach (bool right in new[] { true, false })
        {
            Transform hand = right ? arms.rightHand : arms.leftHand;
            float side = right ? 1f : -1f;
            Vector3 fingers = camera.rotation * Vector3.Slerp(new Vector3(-0.12f * side, 0.1f, 1f), new Vector3(-0.15f * side, 0.9f, 0.45f), up).normalized;
            Vector3 palm = camera.rotation * new Vector3(-side, 0f, 0.1f);
            Quaternion turn = arms.HandTurn(right, fingers, palm);
            Vector3 position = mask.TransformPoint(new Vector3(0.095f * side, 0.01f, 0.03f)) - fingers * 0.075f - palm.normalized * 0.025f;
            position = Vector3.Lerp(hand.position, position, moment.Hands);
            turn = Quaternion.Slerp(hand.rotation, turn, moment.Hands);
            SoldierAnimationDriver.SolveTwoBone(right ? arms.rightUpper : arms.leftUpper, right ? arms.rightLower : arms.leftLower, hand, position, turn, 1f);
            arms.Fold(right, Vector3.Distance(camera.position, position) < HandClearance);
        }
    }

    // From the eye (right, up, ahead) to the middle of the head it goes on.
    private static readonly Vector3 MaskLow = new Vector3(0f, -0.62f, 0.3f);
    private static readonly Vector3 MaskHalfWay = new Vector3(0f, -0.2f, 0.62f);
    private static readonly Vector3 MaskAtFace = new Vector3(0f, -0.07f, 0.08f);

    // Turns the motion root: body motion (about the right hand's grip, in
    // the view's frame) after the action (about the grip, in the held
    // thing's own frame). The grip and frame come from the held thing's pose
    // relative to the root, so they do not depend on the root's own pose.
    // Shared with the editor previews.
    public static void PlaceMotionRoot(Transform root, Held held, HeldPose pose, Vector3 bobShift, Vector3 bobAngles)
    {
        Vector3 pivot = Vector3.zero;
        Quaternion frame = Quaternion.identity;

        if (held.model != null)
        {
            Transform m = held.model;
            Vector3 position = root.InverseTransformPoint(m.position);
            Quaternion rotation = Quaternion.Inverse(root.rotation) * m.rotation;
            float scale = m.lossyScale.x / Mathf.Max(1e-4f, root.lossyScale.x);
            bool hasGrips = held.grips != null && held.grips.valid;

            pivot = hasGrips ? position + rotation * (held.grips.rightGrip * scale) : position;
            frame = hasGrips && held.weapon ? held.grips.Frame(rotation) : Quaternion.identity;
        }

        Quaternion local = Quaternion.AngleAxis(pose.yaw, Vector3.up)
            * Quaternion.AngleAxis(-pose.pitch, Vector3.right)
            * Quaternion.AngleAxis(-pose.roll, Vector3.forward);
        Quaternion actionTurn = frame * local * Quaternion.Inverse(frame);
        Vector3 actionMove = pivot + frame * new Vector3(pose.x, pose.y, pose.z) - actionTurn * pivot;

        Quaternion bobTurn = Quaternion.AngleAxis(bobAngles.y, Vector3.up)
            * Quaternion.AngleAxis(-bobAngles.x, Vector3.right)
            * Quaternion.AngleAxis(-bobAngles.z, Vector3.forward);
        Vector3 bobMove = pivot + bobShift - bobTurn * pivot;

        root.localRotation = bobTurn * actionTurn;
        root.localPosition = bobTurn * actionMove + bobMove;

        if (pose.swing > 0f && held.model != null && root.parent != null)
        {
            PlaceSwing(root, held, pose);
        }
        else if (!held.weapon && Mathf.Max(pose.wrap, pose.reach) > 0f && held.model != null && root.parent != null)
        {
            // The roll in his hand round his forearm, or out to the other man.
            float around = pose.circle * Mathf.Deg2Rad;
            Vector3 to = pose.wrap > 0f ? ForearmFromEye + new Vector3(0.05f, Mathf.Cos(around) * 0.07f, Mathf.Sin(around) * 0.07f)
                : ReachFromEye + new Vector3(0.2f - Mathf.Sin(around) * 0.03f, -Mathf.Cos(around) * 0.03f, 0f);
            root.position += (root.parent.TransformPoint(to) - held.model.position) * Mathf.Max(pose.wrap, pose.reach);
        }
        else if (!held.weapon && pose.toMouth > 0f && held.model != null && root.parent != null)
        {
            // Up to his lips, straight out from them.
            Quaternion turn = Quaternion.Slerp(Quaternion.identity, root.parent.rotation * Quaternion.Inverse(held.model.rotation), pose.toMouth);
            Vector3 at = Vector3.Lerp(held.model.position, root.parent.TransformPoint(LipsFromEye), pose.toMouth);
            root.SetPositionAndRotation(at + turn * (root.position - held.model.position), turn * root.rotation);
        }
    }

    private static readonly Vector3 LipsFromEye = new Vector3(0.01f, -0.115f, 0.24f);
    private static readonly Vector3 ForearmFromEye = new Vector3(0f, -0.2f, 0.4f);
    private static readonly Vector3 ReachFromEye = new Vector3(-0.1f, -0.2f, 0.5f);

    // From the eye (right, up, ahead).
    private static readonly Vector3 SwingUpHands = new Vector3(0.27f, -0.06f, 0.3f);
    private static readonly Vector3 SwingOverHands = new Vector3(0.16f, 0.08f, 0.46f);
    private static readonly Vector3 SwingDownHands = new Vector3(0.06f, -0.21f, 0.42f);
    private static readonly Vector3 SwingDownTool = new Vector3(-0.14f, -0.2f, 1f);

    private static Transform swungModel;
    private static ToolShape swungShape;

    // The same blow as others see (SoldierAnimationDriver.ApplySwing), brought
    // up to where he can see it: it lands just under the crosshair.
    private static void PlaceSwing(Transform root, Held held, HeldPose pose)
    {
        Transform tool = held.model;
        Transform eye = root.parent;
        ToolShape shape = Shape(held);
        ToolShape.Arc(SwingUpHands, SwingOverHands, SwingDownHands, SwingDownTool, pose.swingDown, out Vector3 hands, out Vector3 shaft);
        Quaternion wanted = shape.Turn(eye.rotation * shaft, eye.right, tool.rotation, pose.swing < 0.05f && pose.swingDown <= 0f);
        Vector3 grip = shape.grip * tool.lossyScale.x;
        Quaternion turned = Quaternion.Slerp(tool.rotation, wanted, pose.swing);
        Vector3 at = Vector3.Lerp(tool.position + tool.rotation * grip, eye.TransformPoint(hands), pose.swing) - turned * grip;
        Quaternion turn = turned * Quaternion.Inverse(tool.rotation);
        root.SetPositionAndRotation(at + turn * (root.position - tool.position), turn * root.rotation);
    }

    private static ToolShape Shape(Held held)
    {
        if (swungModel != held.model || swungShape == null)
        {
            swungModel = held.model;
            swungShape = ToolShape.Of(held.model, held.grips, held.model.position, held.edged, held.oneHanded);
        }

        return swungShape;
    }

    private float running, climbing, climbedY, climbedAt = -9f, vaulting;
    private Vector3 vaultHand, vaultAhead = Vector3.forward;

    // Whatever his hands do comes first, and the gun is up again before the sprint lets
    // him shoot (WeaponData.sprintFireLockoutTime).
    private void UpdateCarry(float dt, HeldStance stance)
    {
        bool free = action == HeldAction.None && cookWeight <= 0f && aimBlend <= 0f;
        bool runs = controller != null && controller.IsSprinting && (controller.IsGrounded || controller.IsVaulting) && body != null && new Vector2(body.velocity.x, body.velocity.z).magnitude > 2f;

        if (controller != null && (controller.IsClambering || controller.IsOnLadder && Mathf.Abs(transform.position.y - climbedY) > 0.4f * dt))
        {
            climbedAt = Time.time;
        }

        climbedY = transform.position.y;
        bool climbs = Time.time - climbedAt < 0.25f;
        running = Mathf.MoveTowards(running, runs && free && !climbs ? 1f : 0f, dt / (runs ? 0.3f : 0.22f));
        climbing = Mathf.MoveTowards(climbing, climbs && free ? 1f : 0f, dt / 0.25f);

        // One hand on the sandbags he goes over, the gun stays in the other.
        bool over = false;

        if (controller != null && free && controller.TryGetVaultHand(out Vector3 spot, out Vector3 ahead))
        {
            over = true;
            vaultHand = spot;
            vaultAhead = ahead;
        }

        vaulting = Mathf.MoveTowards(vaulting, over ? 1f : 0f, dt / (over ? 0.1f : 0.2f));
    }

    // Moved and turned in his view (up, right, clockwise). Shared with the editor's pictures.
    public static void Carry(HeldStance stance, float running, float climbing, out Vector3 shift, out Vector3 angles)
    {
        bool gun = stance == HeldStance.Rifle;
        shift = (gun ? new Vector3(-0.015f, -0.045f, -0.02f) : new Vector3(0f, -0.04f, 0f)) * running + new Vector3(0.02f, -0.42f, -0.04f) * climbing;
        angles = (gun ? new Vector3(9f, -34f, -12f) : stance == HeldStance.Pistol ? new Vector3(24f, -6f, 0f) : new Vector3(-7f, 0f, 0f)) * running
            + new Vector3(-24f, -10f, 0f) * climbing;
    }

    // Over sandbags: a little down and tipped to the side of the hand that has it.
    public static readonly Vector3 VaultShift = new Vector3(0.03f, -0.05f, -0.03f), VaultAngles = new Vector3(4f, -8f, -11f);

    // The bayonet levelled: from the right across his view, or the barrel would hide the blade.
    public static readonly Vector3 ChargeShift = new Vector3(0.05f, -0.03f, 0.04f), ChargeAngles = new Vector3(9f, -7f, -24f);

    private void UpdateBodyMotion(float dt, out Vector3 shift, out Vector3 angles)
    {
        float still = Mathf.Lerp(1f, aimMotionShare, aimBlend);

        // Walk bob: a figure of eight, one dip per step.
        Vector3 velocity = body != null ? body.velocity : Vector3.zero;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        bool grounded = controller == null || controller.IsGrounded;
        float walk = controller != null ? Mathf.Max(0.5f, controller.walkSpeed) : 3f;
        bobPhase = (bobPhase + speed * dt / Mathf.Max(0.1f, stepLength) * Mathf.PI) % (Mathf.PI * 2f);
        sprintShare = Mathf.MoveTowards(sprintShare, controller != null && controller.IsSprinting ? 1f : 0f, dt / 0.25f);
        bobWeight = Mathf.Lerp(bobWeight, grounded && speed > 0.3f ? Mathf.Clamp(speed / walk, 0f, 1.6f) : 0f, 1f - Mathf.Exp(-8f * dt));
        float bob = bobWeight * still * Mathf.Lerp(1f, sprintBobScale, sprintShare);
        float side = Mathf.Sin(bobPhase);
        float dip = side * side;

        // Look sway: the weapon lags behind turning.
        float yaw = transform.eulerAngles.y;
        float pitch = controller != null ? controller.Pitch : 0f;
        float yawRate = 0f, pitchRate = 0f;

        if (hasLastLook && dt > 0f)
        {
            yawRate = Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -720f, 720f);
            pitchRate = Mathf.Clamp(Mathf.DeltaAngle(lastPitch, pitch) / dt, -720f, 720f);
        }

        lastYaw = yaw;
        lastPitch = pitch;
        hasLastLook = true;

        Vector3 swayAnglesTarget = new Vector3(
            Mathf.Clamp(pitchRate * swayDegreesPerTurn, -swayMaxDegrees, swayMaxDegrees),
            Mathf.Clamp(-yawRate * swayDegreesPerTurn, -swayMaxDegrees, swayMaxDegrees),
            Mathf.Clamp(yawRate * swayDegreesPerTurn * 0.5f, -swayMaxDegrees, swayMaxDegrees)) * still;
        Vector3 swayShiftTarget = new Vector3(
            Mathf.Clamp(-yawRate * swayShiftPerTurn, -swayMaxShift, swayMaxShift),
            Mathf.Clamp(pitchRate * swayShiftPerTurn, -swayMaxShift, swayMaxShift),
            0f) * still;

        // Setting off it is left behind, stopping it goes on a little; and it tips the way he goes sideways.
        Vector3 local = transform.InverseTransformDirection(velocity);
        usualSpeed = Vector3.Lerp(usualSpeed, local, 1f - Mathf.Exp(-6f * dt));
        Vector3 gained = Vector3.ClampMagnitude((local - usualSpeed) * lagPerSpeed, lagMost) * still;
        swayAnglesTarget.z += Mathf.Clamp(local.x / walk, -1.4f, 1.4f) * leanDegrees * still;

        swayPitch.Step(dt, swayFrequency, swayDamping, swayAnglesTarget.x);
        swayYaw.Step(dt, swayFrequency, swayDamping, swayAnglesTarget.y);
        swayRoll.Step(dt, swayFrequency, swayDamping, swayAnglesTarget.z);
        swayAcross.Step(dt, swayFrequency, swayDamping, swayShiftTarget.x);
        swayUp.Step(dt, swayFrequency, swayDamping, swayShiftTarget.y);
        lagAcross.Step(dt, swayFrequency, swayDamping, -gained.x);
        lagAlong.Step(dt, swayFrequency, swayDamping, -gained.z);
        stepDown.Step(dt, FeelRules.HeadFrequency * 1.2f, FeelRules.HeadDamping);
        Vector3 swayShift = new Vector3(swayAcross.at + lagAcross.at, swayUp.at + stepDown.at * stepDrop * still, lagAlong.at);
        Vector3 swayAngles = new Vector3(swayPitch.at + stepDown.at * stepNod * still, swayYaw.at, swayRoll.at);

        // Landing: a dip that springs back.
        if (!grounded && body != null)
        {
            airSpeed = Mathf.Min(airSpeed, body.velocity.y);
        }

        if (grounded && !wasGrounded)
        {
            landVelocity -= Mathf.Min(-airSpeed * landDipPerSpeed * 10f, landMaxDip * 10f);
            airSpeed = 0f;
        }

        wasGrounded = grounded;
        landVelocity += (-140f * landOffset - 19f * landVelocity) * dt;
        landOffset = Mathf.Clamp(landOffset + landVelocity * dt, -landMaxDip, landMaxDip);

        // Breathing.
        float breath = Mathf.Sin(Time.time * 1.4f);

        shift = new Vector3(side * bobSide * bob, -dip * bobHeight * bob + breath * 0.0012f * still + landOffset, 0f) + swayShift;
        angles = swayAngles + new Vector3(landOffset * 150f + Mathf.Sin(Time.time * 1.4f + 0.6f) * 0.2f * still, 0f, side * bobRollDegrees * bob);
    }

    // One foot comes down (FootstepAudio): the gun with it, and the bob is at its lowest just then.
    public void Footfall()
    {
        float off = Mathf.Repeat(Mathf.PI * 0.5f - bobPhase + Mathf.PI * 0.5f, Mathf.PI) - Mathf.PI * 0.5f;
        bobPhase += bobWeight < 0.1f ? off : off * 0.3f;
        stepDown.Push(-(controller != null && controller.IsSprinting ? 1.6f : controller != null && controller.IsCrouching ? 0.5f : 1f),
            FeelRules.HeadFrequency * 1.2f, FeelRules.HeadDamping);
    }

    // A thrown grenade leaves the hand until the next one comes up.
    private void HideThrown(Held held, bool hide)
    {
        if (hide && hiddenForThrow == null && held.model != null && !held.weapon)
        {
            hiddenForThrow = held.model.GetComponentsInChildren<Renderer>();

            foreach (Renderer itemRenderer in hiddenForThrow)
            {
                itemRenderer.enabled = false;
            }
        }
        else if (!hide && hiddenForThrow != null)
        {
            foreach (Renderer itemRenderer in hiddenForThrow)
            {
                if (itemRenderer != null)
                {
                    itemRenderer.enabled = true;
                }
            }

            hiddenForThrow = null;
        }
    }

    private void EnsureArms()
    {
        Team team = playerTeam != null ? playerTeam.team : Team.AlliedPowers;

        if (arms != null && team == armsTeam)
        {
            return;
        }

        if (arms != null && arms.root != null)
        {
            Destroy(arms.root);
        }

        arms = null;
        armsTeam = team;

        if (visuals == null || view == null || team == Team.Neutral)
        {
            return;
        }

        GameObject prefab = team == Team.CentralPowers ? visuals.centralArms : visuals.alliedArms;
        arms = Arms.Create(prefab, view.transform, visuals.armsPosition);

        if (arms != null && !arms.Complete)
        {
            Destroy(arms.root);
            arms = null;
        }
    }

    private static bool Visible(Transform model)
    {
        if (model == null || !model.gameObject.activeInHierarchy)
        {
            return false;
        }

        Renderer modelRenderer = model.GetComponentInChildren<Renderer>();
        return modelRenderer != null && modelRenderer.enabled;
    }

    public bool ResolveHeld(out Held held)
    {
        held = default;

        if (visuals == null)
        {
            return false;
        }

        int slot = slots != null ? slots.ActiveSlot : 1;

        if (slot == 1)
        {
            if (rifle == null || rifle.weaponHolder == null || setup == null)
            {
                return false;
            }

            WeaponVisuals.WeaponModel entry = visuals.Get(setup.AssignedWeapon);
            Transform model = entry != null ? rifle.weaponHolder.Find("WeaponViewModel") : rifle.weaponHolder;

            if (model == null)
            {
                return false;
            }

            held.model = model;
            held.grips = entry != null ? entry.grips : visuals.defaultGrips;
            held.stance = WeaponProfiles.IsPistol(setup.AssignedWeapon) ? HeldStance.Pistol : HeldStance.Rifle;
            held.weapon = true;
            return true;
        }

        GameObject item = slots != null ? slots.HeldItem : null;
        WeaponVisuals.WorldItem worldItem = visuals.GetItem(slots != null ? slots.HeldItemId : null);

        if (item == null || worldItem == null)
        {
            return false;
        }

        held.model = item.transform;
        held.grips = worldItem.grips;
        held.stance = worldItem.stance;
        held.weapon = false;
        held.edged = worldItem.Edged;
        held.oneHanded = worldItem.OneHanded;
        return true;
    }

    // Both hands onto the held thing (shared with the editor previews).
    public static void PoseArms(Arms arms, Held held, HeldPose pose, Transform camera, float boltTravel, float loadTravel)
    {
        WeaponVisuals.HandGrips g = held.grips;
        Transform m = held.model;
        float scale = m.lossyScale.x;

        // Forearms back to full length before solving (folded last frame).
        arms.Fold(true, false);
        arms.Fold(false, false);

        WeaponVisuals.HandGrips.Hand(g.rightGrip, g.rightOffset, g.rightEuler, m.position, m.rotation, scale,
            out Vector3 rightPosition, out Quaternion rightRotation);

        if (g.bolt && pose.rightToBolt > 0.001f)
        {
            Quaternion frame = g.Frame(m.rotation);
            Vector3 atBolt = rightPosition + m.rotation * ((g.boltPoint - g.rightGrip) * scale)
                + frame * GunParts.BoltShift(pose, g, scale, boltTravel);
            rightPosition = Vector3.Lerp(rightPosition, atBolt, pose.rightToBolt);
        }

        SoldierAnimationDriver.SolveTwoBone(arms.rightUpper, arms.rightLower, arms.rightHand, rightPosition, rightRotation, 1f);

        // A hand right at the eye (a stock's wrist when aimed close) would
        // fill the view: fold that forearm away instead.
        arms.Fold(true, Vector3.Distance(camera.position, rightPosition) < HandClearance);

        // Left hand: on the fore-end, to the loading point while reloading,
        // else down out of sight.
        Vector3 leftPosition;
        Quaternion leftRotation;

        if (g.leftHand)
        {
            WeaponVisuals.HandGrips.Hand(g.leftGrip, g.leftOffset, g.leftEuler, m.position, m.rotation, scale, out leftPosition, out leftRotation);

            // A little lower than seen from outside: the fingertips that curl
            // over a thin fore-end would cover the front sight.
            leftPosition += g.Frame(m.rotation) * (Vector3.down * (g.fromAbove ? 0f : LeftHandDrop)) + g.PumpShift(pose, m.rotation);
        }
        else
        {
            leftPosition = camera.TransformPoint(new Vector3(-0.2f, -0.62f, 0.05f));
            leftRotation = arms.leftHand.rotation;
        }

        // His belt is below the view, to the left.
        GunParts.LeftHand(pose, g, m, loadTravel, camera.TransformPoint(PouchFromEye),
            camera.rotation * GunParts.LeftHandTurn(new Vector3(0.35f, -0.5f, 0.8f), Vector3.right), ref leftPosition, ref leftRotation);

        float swing = held.oneHanded ? 0f : pose.swing;

        if (swing > 0f)
        {
            Shape(held).LeftHand(m, camera.right, camera.forward, out Vector3 onShaft, out Quaternion shaftRotation);
            leftPosition = Vector3.Lerp(leftPosition, onShaft, swing);
            leftRotation = Quaternion.Slerp(leftRotation, shaftRotation, swing);
        }

        float hands = Mathf.Max(pose.wrap, pose.reach);

        if (hands > 0f)
        {
            float around = pose.circle * Mathf.Deg2Rad;
            Vector3 to = pose.wrap > 0f ? ForearmFromEye + new Vector3(0.12f, 0f, 0.02f)
                : ReachFromEye + new Vector3(Mathf.Sin(around) * 0.03f, Mathf.Cos(around) * 0.03f, 0f);
            Quaternion turn = pose.wrap > 0f ? GunParts.LeftHandTurn(new Vector3(0.95f, 0.1f, 0.25f), Vector3.back)
                : GunParts.LeftHandTurn(new Vector3(0.35f, 0f, 0.95f), Vector3.down);
            leftPosition = Vector3.Lerp(leftPosition, camera.TransformPoint(to), hands);
            leftRotation = Quaternion.Slerp(leftRotation, camera.rotation * turn, hands);
        }

        // From above on the handle, his arm over the gun.
        float over = g.fromAbove ? 1f - Mathf.Max(Mathf.Max(swing, hands), Mathf.Max(pose.leftToLoad, pose.leftToPouch)) : 0f;
        arms.ShiftLeft(camera.rotation * ShoulderOut * over);
        if (g.fromAbove) GunParts.ReachOver(arms.leftUpper, arms.leftLower, arms.leftHand, leftPosition, leftRotation, camera.rotation * ElbowOut, 1f, over);
        else GunParts.ReachLeft(arms.leftUpper, arms.leftLower, arms.leftHand, leftPosition, leftRotation, 1f, Mathf.Max(Mathf.Max(swing, hands), Mathf.Max(pose.leftToLoad, pose.leftToPouch)));
        arms.Fold(false, Vector3.Distance(camera.position, leftPosition) < HandClearance);

        if (held.weapon)
        {
            GunParts.Of(m, g).Apply(pose, g, arms.leftHand, boltTravel, loadTravel);
        }
    }

    // The arm on a handle on top of the gun comes up from below the view, clear of the crosshair (the user, after a
    // picture of Team Fortress 2's Heavy): the elbow under the hand, the shoulder in towards the gun.
    private static readonly Vector3 ElbowOut = new Vector3(-0.2f, -1f, 0f), ShoulderOut = new Vector3(0.18f, 0.1f, 0f);
    private static readonly Vector3 PouchFromEye = new Vector3(-0.17f, -0.52f, 0.2f);

    // Closer than this to the camera a hand (wrist) is folded away.
    public const float HandClearance = 0.16f;

    // How much lower the left hand holds a fore-end in first person (m).
    public const float LeftHandDrop = 0.03f;
}
