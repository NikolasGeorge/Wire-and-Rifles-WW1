using UnityEngine;

// What a garrison soldier looks like on a client: a copy of his team's
// soldier rig (cloned from a practice dummy, as a remote player's is) at the
// post, the team's rifle or the LMG in hand, turning to whoever
// GarrisonManager says he is on, firing, and falling back when killed. Its
// hitboxes carry GarrisonBody so a hit reports the post. Never made on
// headless servers (they need no bodies: hits are checked by distance).
public class GarrisonSoldierView : MonoBehaviour
{
    public GarrisonPost Post { get; private set; }
    public int Index { get; private set; }

    private GarrisonManager manager;
    private Transform rig;
    private SoldierAnimationDriver driver;
    private Animator animator;
    private Collider[] hitboxes;
    private Vector3 rigBasePosition;
    private Quaternion facing;

    private float yaw;
    private float pitch;

    // Turned to a flanker (GarrisonManager.ObserversTurn): the way he faces
    // from his window's facing, turning to turnGoal at the server's rate.
    private float turn;
    private float turnGoal;
    private float turnSpeed;
    private float turnFrom;
    private float yawSpeed, pitchSpeed;
    private bool aiming;
    private Transform target;
    private Vector3 lastShotAt;
    private float lookAtShotUntil;

    private GarrisonManager.PostState state = GarrisonManager.PostState.Manned;
    private float fall;
    private HelmetPopOff helmet;

    // Killed: a fall clip has the body (else the whole rig is tipped over),
    // turned this far on the way down to where there is room.
    private bool fallClip;
    private float fallYaw;

    private const float TurnSpeed = 210f;     // degrees per second
    private const float AimSmooth = 0.1f;     // seconds behind whoever he follows
    private const float FallSeconds = 0.45f;
    private const float FallDegrees = 82f;

    public static GarrisonSoldierView Create(GarrisonManager manager, GarrisonPost post, int index, Transform parent)
    {
        GameObject root = new GameObject("Garrison Soldier " + index + " (" + post.team + " " + post.role + ")");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(post.transform.position, post.transform.rotation);

        GarrisonSoldierView view = root.AddComponent<GarrisonSoldierView>();
        view.manager = manager;
        view.Post = post;
        view.Index = index;
        view.facing = Quaternion.Euler(0f, post.transform.eulerAngles.y, 0f);
        view.Build();
        return view;
    }

    private void Build()
    {
        using FrameCosts.Taken cost = FrameCosts.Of("garrison soldier");
        HealthComponent source = FindDummySource(Post.team);

        if (source == null)
        {
            // Never an invisible shooter: a plain body to see and hit.
            if (!warnedNoDummy)
            {
                warnedNoDummy = true;
                Debug.LogWarning("[Garrison] No practice dummy of team " + Post.team + " to copy a soldier from; using plain bodies.");
            }

            BuildFallbackBody();
            return;
        }

        // Copied while this object is switched off, so none of the dummy's
        // scripts wake up in the copy before they are stripped (its health
        // script would "respawn" it and show every hidden part).
        gameObject.SetActive(false);
        GameObject clone = Instantiate(source.gameObject, transform);
        clone.name = "SoldierRig";
        clone.SetActive(true);

        // The dummy's own gameplay goes; GarrisonManager owns all of that.
        // No PlayerTeam either: a garrison soldier never counts on a point.
        DestroyImmediate(clone.GetComponent<HealthComponent>());

        foreach (PlayerTeam team in clone.GetComponentsInChildren<PlayerTeam>(true))
        {
            DestroyImmediate(team);
        }

        foreach (DownedWorldMarker marker in clone.GetComponentsInChildren<DownedWorldMarker>(true))
        {
            DestroyImmediate(marker.gameObject);
        }

        foreach (ReviveInteractor leftOver in clone.GetComponentsInChildren<ReviveInteractor>(true))
        {
            DestroyImmediate(leftOver);
        }

        helmet = clone.GetComponentInChildren<HelmetPopOff>(true);

        if (helmet != null)
        {
            helmet.autoReset = false;
        }

        foreach (Rigidbody body in clone.GetComponentsInChildren<Rigidbody>(true))
        {
            if (helmet != null && helmet.helmet != null && body.transform == helmet.helmet)
            {
                continue;
            }

            DestroyImmediate(body);
        }

        gameObject.SetActive(true);
        rig = clone.transform;
        rig.localScale = source.transform.lossyScale;
        rig.SetPositionAndRotation(transform.position, facing);

        // Rest pose: the lowest point of the body mesh (only the skinned
        // meshes that draw; a stray or switched-off renderer must not count).
        float restSole = float.MaxValue;

        foreach (SkinnedMeshRenderer part in clone.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            if (part.enabled)
            {
                restSole = Mathf.Min(restSole, part.bounds.min.y);
            }
        }

        rigBasePosition = rig.position;

        animator = clone.GetComponentInChildren<Animator>(true);

        if (animator == null && manager.SoldierAvatar != null)
        {
            SkinnedMeshRenderer mesh = clone.GetComponentInChildren<SkinnedMeshRenderer>(true);

            if (mesh != null)
            {
                Transform rigRoot = mesh.rootBone != null ? mesh.rootBone : mesh.transform;

                while (rigRoot.parent != null && rigRoot.parent != clone.transform)
                {
                    rigRoot = rigRoot.parent;
                }

                animator = rigRoot.gameObject.AddComponent<Animator>();
                animator.avatar = manager.SoldierAvatar;
            }
        }

        // Always the soldier's own avatar: the scene dummies' Animator is
        // switched off and holds the animation pack's mannequin avatar
        // (HumanM_ModelAvatar). That one is human too but does not fit this
        // skeleton, so nothing binds: T-pose, no hand bone for the rifle.
        if (animator != null && manager.SoldierAvatar != null)
        {
            animator.avatar = manager.SoldierAvatar;
        }

        if (animator != null && manager.SoldierController != null)
        {
            animator.runtimeAnimatorController = manager.SoldierController;
            animator.applyRootMotion = false;
            // As players: the driver bends the spine after the animation
            // every frame, which only holds if the animation always writes.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            animator.Rebind();

            driver = animator.gameObject.AddComponent<SoldierAnimationDriver>();
            driver.animator = animator;
            driver.movementRoot = rig;
            driver.poseSource = Pose;
            driver.crouchDrop = manager.CrouchDrop;   // a player's crouch, not the driver's default
            driver.CacheRig();

            // The same men every round: they belong to their bunker.
            SoldierKit.Dress(clone, animator, helmet != null ? helmet.helmet : null, Post.team,
                SoldierLookRules.Get(Post.role == GarrisonRole.Lmg ? PlayerClass.Support : PlayerClass.Assault, Index * 7919 + 17, false), driver);

            // Quick with their masks: gas does not clear a bunker, it only
            // spoils their aim (GarrisonManager).
            SoldierKit.FitMask(clone, helmet != null ? helmet.helmet : null, Post.team, this,
                WantsMask);
            Arm();
        }

        StandOnFloor(restSole);

        bool handBound = animator != null && animator.isHuman && animator.GetBoneTransform(HumanBodyBones.RightHand) != null;

        if (!warnedNoRig && (!handBound || driver == null))
        {
            warnedNoRig = true;
            Debug.LogWarning("[Garrison] Soldier rig not animated. Animator: " + (animator != null)
                + ", avatar: " + (animator != null && animator.avatar != null ? animator.avatar.name : "none")
                + ", hand bone: " + handBound
                + ", controller: " + (manager.SoldierController != null) + ", soldier avatar found: " + (manager.SoldierAvatar != null));
        }

        clone.AddComponent<GarrisonBody>().PostIndex = Index;
        SoldierHitboxes.Fit(clone, animator);
        hitboxes = clone.GetComponentsInChildren<Collider>(true);

        // The hitboxes move with the bones: a kinematic body makes them one
        // moving compound rather than hundreds of static colliders being
        // moved every frame.
        Rigidbody compound = clone.AddComponent<Rigidbody>();
        compound.isKinematic = true;
        compound.useGravity = false;
    }

    private static bool warnedNoDummy;
    private static bool warnedNoRig;
    private static bool loggedFit;
    private static readonly RaycastHit[] floorHits = new RaycastHit[16];

    // Soles on the floor. The floor is found under him (not taken from the
    // post); the rest pose is stood on it here, then the animation driver
    // keeps the soles on it every frame (the clips carry their own hip
    // height: measured up to half a metre above the rest pose).
    private float floorY;

    private void StandOnFloor(float restSole)
    {
        floorY = FloorBelow(transform.position);
        float sole = restSole < float.MaxValue ? restSole : rig.position.y;

        if (driver != null)
        {
            driver.groundHeight = () => floorY;

            if (driver.SoleHeight(out float boneSole))
            {
                sole = boneSole;
            }
        }

        rig.position += Vector3.up * (floorY - sole);
        rigBasePosition = rig.position;

        if (!loggedFit)
        {
            loggedFit = true;
            Debug.Log("[Garrison] Soldier fit (post " + Index + "): floor " + (floorY - transform.position.y).ToString("+0.00;-0.00")
                + " m from the post.");
        }
    }

    // The driver moves the rig to keep the feet down; the fall and the
    // re-manning start from where he last stood.
    private void LateUpdate()
    {
        // Only the height: he steps about round his post (GarrisonRules.Stand).
        if (rig != null && state == GarrisonManager.PostState.Manned)
        {
            rigBasePosition.y = rig.position.y;
        }
    }

    // The first solid surface under the post (not a player, not a garrison
    // soldier, not himself).
    private float FloorBelow(Vector3 feet)
    {
        int count = Physics.RaycastNonAlloc(feet + Vector3.up * 1f, Vector3.down, floorHits, 4f, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        float floor = feet.y;

        for (int i = 0; i < count; i++)
        {
            Collider hit = floorHits[i].collider;

            if (hit == null || floorHits[i].distance >= nearest || hit.transform.IsChildOf(transform)
                || hit.GetComponentInParent<GarrisonBody>() != null || hit.GetComponentInParent<PlayerNetworkSetup>() != null)
            {
                continue;
            }

            nearest = floorHits[i].distance;
            floor = floorHits[i].point.y;
        }

        return floor;
    }

    // A capsule body and a head, in the team's colour, with hitboxes.
    private void BuildFallbackBody()
    {
        GameObject body = new GameObject("FallbackBody");
        body.transform.SetParent(transform, false);
        body.transform.rotation = facing;

        Color colour = Post.team == Team.CentralPowers ? new Color(0.45f, 0.47f, 0.42f) : new Color(0.5f, 0.43f, 0.3f);
        float top = Post.eyeHeight + 0.15f;

        GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        torso.name = "TorsoHitbox";
        torso.transform.SetParent(body.transform, false);
        torso.transform.localScale = new Vector3(0.5f, (top - 0.25f) * 0.5f, 0.35f);
        torso.transform.localPosition = Vector3.up * ((top - 0.25f) * 0.5f);
        torso.GetComponent<Renderer>().material.color = colour;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "HeadHitbox";
        head.transform.SetParent(body.transform, false);
        head.transform.localScale = Vector3.one * 0.26f;
        head.transform.localPosition = Vector3.up * Post.eyeHeight;
        head.GetComponent<Renderer>().material.color = colour * 0.8f;
        HitboxDamageZone headZone = head.AddComponent<HitboxDamageZone>();
        headZone.zoneName = "Head";
        headZone.damageMultiplier = 2f;
        headZone.countsAsHeadshot = true;

        rig = body.transform;
        rigBasePosition = rig.position;
        body.AddComponent<GarrisonBody>().PostIndex = Index;
        hitboxes = body.GetComponentsInChildren<Collider>(true);

        Rigidbody compound = body.AddComponent<Rigidbody>();
        compound.isKinematic = true;
        compound.useGravity = false;
    }

    // The team's rifle (Lee-Enfield / Gewehr 98) or the LMG, as players
    // carry them, or an elite's; the Sentry's at the shoulder, for his hip is below the window.
    private void Arm()
    {
        WeaponVisuals visuals = WeaponVisuals.Load();

        if (visuals == null || driver == null)
        {
            return;
        }

        // The Central gunners have the MG 08/15; it shoots like the Lewis gun.
        WeaponId weapon = EliteGun is WeaponId own ? own : Post.role != GarrisonRole.Lmg ? WeaponId.BoltAction : Post.team == Team.CentralPowers ? WeaponId.Mg08 : WeaponId.Lmg;
        WeaponVisuals.WorldWeapon world = visuals.AtTheShoulder(visuals.GetWorld(weapon, Post.team));
        GameObject model = driver.SetPrimary(world);

        if (model != null && world != null)
        {
            WeaponVisuals.WeaponModel firstPerson = visuals.Get(world.weapon);

            if (firstPerson != null && firstPerson.model == world.model)
            {
                WeaponVisuals.Dress(model, firstPerson);
            }
        }
    }

    private ushort Pose()
    {
        return SoldierPoseRules.Pack(Post.crouch, aiming, false, pitch, 1);
    }

    // ---- Killed: he goes limp (SoldierRagdoll) ----

    private SoldierRagdoll ragdoll;
    private Vector3 push;
    private bool pushHead;
    private float pushedAt = -1f;

    // Comes with his death, either just before it or just after.
    public void Push(Vector3 how, bool head, ushort number)
    {
        push = how;
        pushHead = head;
        pushedAt = Time.time;
        body = number;

        if (state == GarrisonManager.PostState.Dead)
        {
            if (ragdoll == null)
            {
                StartRagdoll();
            }
            else if (!limpWithPush)
            {
                limpWithPush = true;
                ragdoll.Hit(Vector3.zero, push, pushHead, Index);
                BodySync.Track(ragdoll, body);
            }
        }
    }

    private bool StartRagdoll()
    {
        if (rig == null || animator == null || !gameObject.activeInHierarchy)
        {
            return false;
        }

        // Not heard yet what killed him: he just folds, and is thrown as it comes.
        limpWithPush = pushedAt >= 0f && Time.time - pushedAt < 1f;
        ragdoll = SoldierRagdoll.Go(animator, Vector3.zero, limpWithPush ? push : Vector3.zero, limpWithPush && pushHead, Index);

        if (limpWithPush)
        {
            BodySync.Track(ragdoll, body);
        }

        return ragdoll != null;
    }

    private ushort body; // his number with BodySync
    private bool limpWithPush;

    // ---- From GarrisonManager ----

    public void SetState(GarrisonManager.PostState next, bool instant)
    {
        if (next == state && !instant)
        {
            return;
        }

        state = next;
        gameObject.SetActive(next != GarrisonManager.PostState.Empty);

        if (rig == null)
        {
            return;
        }

        if (ragdoll != null)
        {
            ragdoll.Stop();
            ragdoll = null;
        }

        bool alive = next == GarrisonManager.PostState.Manned;
        fall = alive ? 0f : instant ? 1f : 0f;

        // Manned again (or out of play): a knocked-off helmet goes back on.
        if (next != GarrisonManager.PostState.Dead && helmet != null)
        {
            helmet.PutBack();
        }

        if (hitboxes != null)
        {
            foreach (Collider hitbox in hitboxes)
            {
                if (hitbox != null)
                {
                    hitbox.enabled = alive;
                }
            }
        }

        if (next == GarrisonManager.PostState.Dead && StartRagdoll())
        {
            fallClip = false;
            fall = 1f;
            return;
        }

        fallClip = next == GarrisonManager.PostState.Dead && StartFall(instant);

        if (driver != null)
        {
            driver.enabled = alive || fallClip;
        }

        if (animator != null && !fallClip)
        {
            animator.enabled = alive;
        }

        if (alive)
        {
            if (driver != null)
            {
                driver.StandUp();
            }

            target = null;
            aiming = false;
            yaw = 0f;
            pitch = 0f;
            turn = 0f;
            turnGoal = 0f;
            turnSpeed = 0f;
            yawSpeed = 0f;
            pitchSpeed = 0f;
            watchUntil = 0f;
            glanceUntil = 0f;
            reloadUntil = 0f;
            pinned = false;
            raised = 0f;
            stood = null;
            rig.SetPositionAndRotation(rigBasePosition, facing);
        }
        else
        {
            ApplyFall();
        }
    }

    // Asked every frame, looked up twice a second.
    private bool WantsMask()
    {
        // The Sentry has no room for one.
        if (EliteRules.MaskOf(Elite) != MaskUse.Own)
        {
            return false;
        }

        if (Time.time >= maskLookAt)
        {
            maskLookAt = Time.time + 0.5f + Index % 7 * 0.01f;
            maskOn = GasField.Near(Post.transform.position, GasRules.NearMetres);
        }

        return maskOn;
    }

    private float maskLookAt;
    private bool maskOn;

    // Most often onto his back: the wall under his window is in front of him.
    private bool StartFall(bool instant)
    {
        if (driver == null)
        {
            return false;
        }

        driver.enabled = true;
        Vector3 forward = facing * Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        float[] room = FallPlacement.Around(transform.position, forward);
        int pick = DownedPoseRules.PickFall(Index, room);
        fallYaw = DownedPoseRules.FallYaw(pick, room);
        return driver.PlayFall(pick, instant);
    }

    public void PlayHit()
    {
        if (state == GarrisonManager.PostState.Manned && driver != null)
        {
            driver.PlayHit();
        }
    }

    // With a toolbox (GarrisonManager): the elite's plates and helmet over what he has on, and his gun. They do not
    // come off again, the next man at the post is made anew.
    public EliteKind Elite { get; private set; }

    // The gun he is heard with.
    private WeaponId Heard => EliteGun ?? (Post.role == GarrisonRole.Lmg ? WeaponId.Lmg : WeaponId.BoltAction);
    private WeaponId? EliteGun => Elite != EliteKind.None ? EliteRules.Gun(EliteRules.Get(Elite), Post.team) : null;

    public void BecomeElite(EliteKind kind)
    {
        Elite = kind;

        if (rig != null && animator != null && driver != null)
        {
            SetContrast(false, null); // or the new pieces would lack it; it comes back at once
            SoldierKit.DressElite(rig.gameObject, animator, helmet != null ? helmet.helmet : null, Post.team, kind, driver);
            driver.StopReload(); // the gun he was loading is gone
            reloadUntil = 0f;
            Arm();
        }
    }

    // His man is gone behind something (GarrisonManager.ServerLose): the gun stays on the spot till he has another.
    private Vector3 watched;
    private float watchUntil;

    public void Watch(Vector3 at)
    {
        target = null;
        watched = at;
        watchUntil = Time.time + GarrisonSenses.HoldSeconds;
    }

    // Something caught his eye or his ear, or the man beside him fell: his head goes round to it.
    private float glanceYaw;
    private float glanceUntil;
    private const float GlanceSeconds = 1.3f;

    public void Glance(float degrees)
    {
        glanceYaw = degrees;
        glanceUntil = Time.time + GlanceSeconds;
    }

    // Back from the window with an empty gun; how, and how long, goes by the gun he has.
    private float reloadUntil;

    public void Reload()
    {
        if (state != GarrisonManager.PostState.Manned || driver == null || !gameObject.activeInHierarchy)
        {
            return;
        }

        float seconds = GarrisonRules.ReloadSeconds(Post.role, Elite, Post.team);
        bool rifle = Post.role == GarrisonRole.Rifleman && Elite == EliteKind.None;
        float until = Time.time + seconds;
        reloadUntil = until;
        lookAtShotUntil = 0f;
        driver.PlayReload(seconds, 1, rifle);
        StartCoroutine(manager.ReloadSounds(Post.Eye, seconds, rifle, driver.HeldMagazine,
            () => state == GarrisonManager.PostState.Manned && reloadUntil == until));
    }

    // Shot at (GarrisonManager.ServerSetPinned): back from the window with his gun and his head down, and
    // up at it only for the next shot.
    private bool pinned;
    private float upUntil;

    public void SetPinned(bool now)
    {
        pinned = now;
        upUntil = 0f;

        if (now)
        {
            lookAtShotUntil = Mathf.Min(lookAtShotUntil, Time.time + GarrisonRules.GoesDownSeconds);
        }
    }

    // His shot follows; should it not (his man is gone), he is down again soon.
    public void ComeUp()
    {
        upUntil = Time.time + GarrisonRules.ComesUpSeconds * 2f;
    }

    public void Burn(float seconds, Team whose)
    {
        if (rig != null && state == GarrisonManager.PostState.Manned)
        {
            BodyFireFx.Attach(rig, seconds, whose, () => state == GarrisonManager.PostState.Manned);
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        watchUntil = 0f;
    }

    public void SetTurnGoal(float degrees)
    {
        turnGoal = GarrisonRules.NormalizeAngle(degrees);

        // From a standstill his head goes first, as on the server.
        if (turnSpeed == 0f && Mathf.Abs(Mathf.DeltaAngle(turn, turnGoal)) > GarrisonRules.GunDownDegrees)
        {
            turnFrom = Time.time + GarrisonRules.HeadFirstSeconds;
        }
    }

    public void PopHelmet(Vector3 direction)
    {
        if (helmet != null && !helmet.IsOff && gameObject.activeInHierarchy)
        {
            helmet.PopOff(direction);
        }
    }

    // ---- Treated like a player: flare spotting, enemy colour boost ----

    private Team spottedBy = Team.Neutral;
    private float spottedUntil;

    public void Spot(Team spottingTeam, float seconds)
    {
        spottedBy = spottingTeam;
        spottedUntil = Time.time + seconds;
    }

    public bool IsSpottedFor(Team viewerTeam)
    {
        return state == GarrisonManager.PostState.Manned && viewerTeam != Team.Neutral
            && viewerTeam == spottedBy && Time.time < spottedUntil;
    }

    private bool contrastOn;
    private readonly System.Collections.Generic.List<(Material material, string property, Color original)> contrastSaved =
        new System.Collections.Generic.List<(Material, string, Color)>();

    public void SetContrast(bool on, PlayerNetworkSetup settings)
    {
        if (on == contrastOn || rig == null)
        {
            return;
        }

        contrastOn = on;

        if (!on)
        {
            foreach (var saved in contrastSaved)
            {
                if (saved.material != null)
                {
                    saved.material.SetColor(saved.property, saved.original);
                }
            }

            contrastSaved.Clear();
            return;
        }

        if (settings == null)
        {
            return;
        }

        foreach (Renderer part in rig.GetComponentsInChildren<Renderer>(true))
        {
            bool wear = SoldierKit.IsEliteWear(part.transform, rig);
            Material[] materials = part.materials;   // per-renderer copies, as for players

            foreach (Material material in materials)
            {
                string property = material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;

                if (property == null)
                {
                    continue;
                }

                Color original = material.GetColor(property);
                material.SetColor(property, wear ? PlayerNetworkSetup.BoostedEliteColour(original) : settings.BoostedEnemyColour(original));
                contrastSaved.Add((material, property, original));
            }

            part.materials = materials;
        }
    }

    public void PlayFire(Vector3 end, bool hitWorld, Vector3 normal)
    {
        if (state != GarrisonManager.PostState.Manned)
        {
            return;
        }

        lastShotAt = end;
        lookAtShotUntil = Time.time + (pinned ? GarrisonRules.GoesDownSeconds : 2.5f);
        upUntil = 0f;

        // Snap most of the way round: the round went where it went.
        TurnTowards(end, 0.25f, true);

        if (driver != null)
        {
            driver.PlayFire(Post.role == GarrisonRole.Rifleman && Elite == EliteKind.None, 1.2f);
        }

        if (driver != null && driver.TryGetBreech(out Vector3 breech, out Quaternion frame))
        {
            manager.EjectBrass(Heard, breech, frame);
        }

        Vector3 muzzle = Muzzle(end);
        GameObject gun = driver != null ? driver.HeldInstance(driver.HeldSlot) : null;

        if (gun != null && gun.activeInHierarchy)
        {
            muzzle = MuzzleFlash.TipOf(gun, (end - muzzle).normalized, muzzle);
        }

        manager.PlayShotEffects(Post.role, Elite, Heard, Post.team, gun != null ? gun.transform : rig != null ? rig : transform, muzzle, end, hitWorld, normal);
    }

    // Roughly where the barrel ends: ahead of the right hand along the shot.
    private Vector3 Muzzle(Vector3 towards)
    {
        Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Vector3 from = hand != null ? hand.position : Post.Eye - Vector3.up * 0.15f;
        Vector3 direction = (towards - from).normalized;
        return from + direction * (Post.role == GarrisonRole.Lmg ? 0.75f : 0.9f);
    }

    private void Update()
    {
        if (rig == null)
        {
            return;
        }

        if (state == GarrisonManager.PostState.Dead)
        {
            if (fall < 1f)
            {
                fall = Mathf.Min(1f, fall + Time.deltaTime / FallSeconds);
                ApplyFall();
            }

            return;
        }

        if (state != GarrisonManager.PostState.Manned || Time.deltaTime <= 0f)
        {
            return;
        }

        // The body comes round with the turn (aiming moves on top of it).
        if (Time.time >= turnFrom && (turn != turnGoal || turnSpeed != 0f))
        {
            float turnBefore = turn;
            turn = GarrisonRules.Turn(turn, turnGoal, ref turnSpeed,
                turnGoal == 0f ? GarrisonRules.BackTurnDegreesPerSecond : GarrisonRules.FlankTurnDegreesPerSecond, Time.deltaTime);
            yaw = GarrisonRules.NormalizeAngle(yaw + Mathf.DeltaAngle(turnBefore, turn));
        }

        // Half way round, or loading, his gun is down.
        bool turning = Mathf.Abs(Mathf.DeltaAngle(turn, turnGoal)) > GarrisonRules.GunDownDegrees;
        bool loading = Time.time < reloadUntil;
        bool down = turning || loading || pinned && Time.time >= upUntil;
        bool tracking = !down && target != null && target.gameObject.activeInHierarchy;
        bool watching = !down && !tracking && Time.time < watchUntil;
        bool atShot = !turning && !loading && Time.time < lookAtShotUntil;
        aiming = tracking || watching || atShot;

        if (tracking)
        {
            TurnTowards(target.position + Vector3.up * GarrisonRules.ChestHeight, Time.deltaTime, false);
        }
        else if (watching)
        {
            TurnTowards(watched, Time.deltaTime, false);
        }
        else if (atShot)
        {
            TurnTowards(lastShotAt, Time.deltaTime, false);
        }
        else
        {
            yaw = GarrisonRules.NormalizeAngle(Mathf.SmoothDampAngle(yaw, turn, ref yawSpeed, 0.3f, TurnSpeed * 0.5f, Time.deltaTime));
            pitch = Mathf.SmoothDamp(pitch, pinned ? PinnedPitch : loading ? LoadingPitch : 0f, ref pitchSpeed, 0.2f, TurnSpeed * 0.5f, Time.deltaTime);
        }

        rig.rotation = facing * Quaternion.Euler(0f, yaw, 0f);

        raised = Mathf.MoveTowards(raised, aiming ? 1f : 0f, Time.deltaTime / RaiseSeconds);
        GarrisonRules.Stand(yaw, raised, out float right, out float forward);
        // His gun is further out and more to the right than his body (SoldierAnimationDriver.SeatGun).
        Vector3 gun = Quaternion.Euler(0f, yaw, 0f) * Vector3.Lerp(new Vector3(0f, 0f, 0.09f), new Vector3(SoldierAnimationDriver.AimAside, 0f, 0.1f), raised);
        Vector3 stand = facing * (new Vector3(right, 0f, forward) - gun);

        // The first frame he is simply there; after that he steps.
        stood = stood.HasValue ? Vector3.MoveTowards(stood.Value, stand, StepSpeed * Time.deltaTime) : stand;
        rig.position = rigBasePosition + stood.Value;

        // Nothing to shoot at: he looks along his window. His eyes (the
        // server's) miss nothing either way.
        if (driver == null)
        {
            return;
        }

        // Where he is about to turn, or what he heard; not with his gun to load.
        if (turning && !loading)
        {
            driver.LookTo(Mathf.DeltaAngle(yaw, turnGoal));
        }
        else if (Time.time < glanceUntil && !loading)
        {
            driver.LookTo(Mathf.DeltaAngle(yaw, glanceYaw));
        }
        else
        {
            driver.LookAbout(!aiming && !pinned && !loading, SoldierAnimationDriver.BotLookDegrees);
        }
    }

    private const float PinnedPitch = 18f;    // looks down
    private const float LoadingPitch = 8f;
    private const float RaiseSeconds = 0.25f;
    private const float StepSpeed = 1.8f;
    private float raised;
    private Vector3? stood;

    private void TurnTowards(Vector3 point, float dt, bool snap)
    {
        Vector3 eye = Post.Eye;
        Vector3 flat = point - eye;
        flat.y = 0f;

        if (flat.sqrMagnitude < 0.01f)
        {
            return;
        }

        // Within the arc round the way he faces now (his window, or where he
        // has turned to).
        float wantYaw = Vector3.SignedAngle(facing * Vector3.forward, flat.normalized, Vector3.up);
        float offTurn = Mathf.Clamp(Mathf.DeltaAngle(turn, wantYaw), -Post.arcLeft - 10f, Post.arcRight + 10f);
        wantYaw = GarrisonRules.NormalizeAngle(turn + offTurn);

        // Positive pitch looks down (the players' convention).
        float wantPitch = -Mathf.Atan2(point.y - eye.y, flat.magnitude) * Mathf.Rad2Deg;
        wantPitch = Mathf.Clamp(wantPitch, -GarrisonRules.MaxPitchUp, GarrisonRules.MaxPitchDown);

        if (snap)
        {
            yaw = wantYaw;
            pitch = wantPitch;
            yawSpeed = 0f;
            pitchSpeed = 0f;
            return;
        }

        // Onto him quickly, and softly at the end: not at one speed and dead still.
        yaw = GarrisonRules.NormalizeAngle(Mathf.SmoothDampAngle(yaw, wantYaw, ref yawSpeed, AimSmooth, TurnSpeed * 1.4f, dt));
        pitch = Mathf.SmoothDamp(pitch, wantPitch, ref pitchSpeed, AimSmooth, TurnSpeed * 1.4f, dt);
    }

    // Falls back from the window, pivoting on the feet (a fall clip does the
    // falling itself: then this only turns him).
    private void ApplyFall()
    {
        if (rig == null || ragdoll != null)
        {
            return;
        }

        Quaternion standing = facing * Quaternion.Euler(0f, yaw, 0f);
        float eased = 1f - (1f - fall) * (1f - fall);

        if (fallClip)
        {
            rig.rotation = standing * Quaternion.Euler(0f, fallYaw * eased, 0f);
            return;
        }

        Vector3 axis = standing * Vector3.right;
        Quaternion tip = Quaternion.AngleAxis(-FallDegrees * eased, axis);
        Vector3 feet = transform.position;

        rig.SetPositionAndRotation(feet + tip * (rigBasePosition - feet), tip * standing);
    }

    // The same one on every computer: Unity lists them in no particular order.
    // Looked for once: it goes through everything in the scene.
    private static readonly System.Collections.Generic.Dictionary<Team, HealthComponent> dummies = new System.Collections.Generic.Dictionary<Team, HealthComponent>();

    public static HealthComponent FindDummySource(Team team)
    {
        if (dummies.TryGetValue(team, out HealthComponent known) && known != null)
        {
            return known;
        }

        HealthComponent found = null;

        foreach (HealthComponent dummy in FindObjectsByType<HealthComponent>(FindObjectsInactive.Include))
        {
            // includeInactive: the dummies live under the switched-off
            // "Old Practice Range (disabled)", and without it Unity finds
            // nothing on an inactive object (not even on itself).
            if (dummy.GetComponentInParent<PlayerNetworkSetup>(true) != null || dummy.GetComponentInParent<GarrisonBody>(true) != null)
            {
                continue;
            }

            PlayerTeam dummyTeam = dummy.GetComponentInParent<PlayerTeam>(true);

            if (dummyTeam == null || dummyTeam.team != team)
            {
                continue;
            }

            if (dummy.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
            {
                continue;
            }

            if (found == null || string.CompareOrdinal(dummy.name, found.name) < 0)
            {
                found = dummy;
            }
        }

        dummies[team] = found;
        return found;
    }
}
