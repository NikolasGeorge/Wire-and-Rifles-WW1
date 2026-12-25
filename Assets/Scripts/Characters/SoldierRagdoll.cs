using System.Collections.Generic;
using UnityEngine;

// A soldier gone limp. Go() takes the Animator of any soldier rig (a player's,
// a garrison man's, a copy in the kill film) in whatever pose it is in, and
// needs nothing else of him: bodies, joints and shapes are made on the spot
// from where his bones are. What he had in his hand falls beside him. Once he
// lies still it is all switched off, until a blast or a bullet throws him; a man
// walking over him does nothing to him (the user's wish). Bury() is the end of
// that. Clients only, and only to look at: bullets pass, nobody is blocked or
// slowed down. Every screen lets him fall by itself and then eases him over to
// how he falls on the one that leads (BodySync, Lead below), so he comes to lie
// the same way for all.
public sealed class SoldierRagdoll : MonoBehaviour
{
    // Bullets and the like do not see this layer; the world still stops it.
    public const int Layer = 2;

    // The solid part of a limb, a child of its bone.
    public const string ShapeName = "Ragdoll";

    private sealed class Part
    {
        public Rigidbody body;
        public CharacterJoint joint;
        public GameObject shape;
        public Collider solid;
    }

    private static readonly List<SoldierRagdoll> all = new List<SoldierRagdoll>();

    // His limbs (0 hips, 1 torso, 2 head, 3-6 arms, 7-10 legs), then his gun.
    private const int Limbs = 11;
    private readonly List<Part> parts = new List<Part>();
    private Transform gun, gunHand;
    private Vector3 gunScale;
    private bool staged;
    private readonly List<(Transform bone, Vector3 position, Quaternion rotation)> before = new List<(Transform, Vector3, Quaternion)>();
    private readonly List<Collider> ownColliders = new List<Collider>();
    private Animator animator;
    private float age;
    private float still;
    private float settling;

    public Transform Hips { get; private set; }

    // Falling, or being thrown about.
    public bool Moving { get; private set; }

    // His number with BodySync. 0 = this screen's own business.
    public ushort Number;

    // walking: how fast he was moving. push: RagdollRules by PushFor, metres a
    // second. head: it hit his head. seed: the same one throws his arms and
    // legs about the same way. staged: in a film, where nothing of today touches
    // him. Null = this rig cannot.
    public static SoldierRagdoll Go(Animator animator, Vector3 walking, Vector3 push, bool head, int seed, bool staged = false)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("ragdoll");
        if (animator == null || !animator.isHuman || !animator.gameObject.activeInHierarchy
            || animator.GetBoneTransform(HumanBodyBones.Hips) == null)
        {
            return null;
        }

        if (animator.TryGetComponent(out SoldierRagdoll old))
        {
            old.Stop();
        }

        // Everybody else's bodies go by this one: from the pose he is in, not one he was left in.
        if (animator.TryGetComponent(out SoldierAnimationDriver soldier))
        {
            soldier.PoseNow();
        }

        GunParts.Settle(animator.gameObject);
        SoldierRagdoll ragdoll = animator.gameObject.AddComponent<SoldierRagdoll>();
        ragdoll.animator = animator;
        ragdoll.staged = staged;

        if (!ragdoll.Build())
        {
            ragdoll.Stop();
            return null;
        }

        ragdoll.Throw(walking, push, head, new System.Random(seed));
        all.Add(ragdoll);
        return ragdoll;
    }

    // What hit him is heard of only now.
    public void Hit(Vector3 walking, Vector3 push, bool head, int seed)
    {
        Wake();
        Throw(walking, push, head, new System.Random(seed));
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    // An explosion throws those who lie there already, too: every client does it
    // to its own.
    public static void Blast(Vector3 at, float radius)
    {
        SoldierEyes.Blast(at, radius);

        foreach (SoldierRagdoll body in all)
        {
            // One who has just been killed by it has had his share.
            if (body.staged || body.parts.Count == 0 || body.Hips == null || body.Moving && body.age < 0.4f)
            {
                continue;
            }

            Vector3 way = body.Hips.position + Vector3.up * 0.3f - at;
            float speed = RagdollRules.Toss(way.magnitude, radius);

            if (speed <= 0f || Physics.Linecast(at + Vector3.up * 0.5f, at + way, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            way.y = 0f;
            // By his number, so that he starts off the same way on every screen.
            var random = new System.Random(body.Number != 0 ? body.Number * 397 + ++body.throws : Random.Range(0, int.MaxValue));
            way = way.sqrMagnitude > 0.01f ? way.normalized : Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward;
            body.Wake();
            body.Throw(Vector3.zero, (way * 0.75f + Vector3.up * 0.66f) * speed, false, random, true);
        }
    }

    // A bullet on its way from one point to another: whoever it goes through
    // bleeds and is jerked by it, lying there or still falling. It does not stop
    // for him. Every client does it to its own.
    public static void Shot(Vector3 from, Vector3 to, float strength = 1f)
    {
        SoldierEyes.Shot(from, to);
        Vector3 way = to - from;
        float length = way.magnitude;

        if (length < 0.1f)
        {
            return;
        }

        way /= length;

        foreach (SoldierRagdoll body in all)
        {
            if (body.staged || body.parts.Count == 0 || body.Hips == null)
            {
                continue;
            }

            float along = Mathf.Clamp(Vector3.Dot(body.Hips.position - from, way), 0f, length);

            if ((from + way * along - body.Hips.position).sqrMagnitude < 2.5f)
            {
                body.HitBy(from, way, length, strength);
            }
        }
    }

    private void HitBy(Vector3 from, Vector3 way, float length, float strength)
    {
        Part struck = null;
        float nearest = length + 0.2f;

        foreach (Collider own in ownColliders)
        {
            // His gun is a box. The shapes are switched off while he lies still:
            // worked out by hand.
            if (!(own is CapsuleCollider limb) || limb.transform.parent == null)
            {
                continue;
            }

            Vector3 middle = limb.transform.position, half = limb.transform.up * Mathf.Max(0f, limb.height * 0.5f - limb.radius);
            float at = Nearest(from, way, middle - half, middle + half, out float off);

            if (off > limb.radius + 0.03f || at <= 0f || at >= nearest)
            {
                continue;
            }

            foreach (Part part in parts)
            {
                if (part.body != null && part.body.transform == limb.transform.parent)
                {
                    struck = part;
                    nearest = at;
                }
            }
        }

        if (struck == null)
        {
            return;
        }

        BloodSpray.Show(from + way * nearest, way, Mathf.Min(1f, strength));
        Wake();
        RagdollRules.Shot(strength, out float jerk, out float all);

        for (int i = 0; i < Limbs && i < parts.Count; i++)
        {
            parts[i].body.linearVelocity += way * (parts[i] == struck ? jerk : all) + Vector3.up * (parts[i] == struck ? jerk * 0.25f : 0f);
        }
    }

    // How far along a line it comes closest to a limb, and how close.
    private static float Nearest(Vector3 from, Vector3 way, Vector3 a, Vector3 b, out float off)
    {
        Vector3 limb = b - a, gap = from - a;
        float limbLimb = Vector3.Dot(limb, limb), wayLimb = Vector3.Dot(way, limb), wayGap = Vector3.Dot(way, gap), limbGap = Vector3.Dot(limb, gap);
        float under = limbLimb - wayLimb * wayLimb;
        float share = limbLimb < 0.00001f || under < 0.00001f ? 0f : Mathf.Clamp01((limbGap - wayLimb * wayGap) / under);
        Vector3 spot = a + limb * share;
        float along = Vector3.Dot(spot - from, way);
        off = (from + way * along - spot).magnitude;
        return along;
    }

    // way: from what hit him to him.
    public static Vector3 PushFor(RagdollCause cause, Vector3 way, float strength = 1f)
    {
        RagdollRules.Push(cause, strength, out float along, out float up);
        way.y = 0f;

        if (way.sqrMagnitude < 0.01f)
        {
            // Right on top of him: any way will do.
            way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        }

        return way.normalized * along + Vector3.up * up;
    }

    // ---- Built from his bones ----

    private Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);

    private bool Build()
    {
        Hips = Bone(HumanBodyBones.Hips);
        Transform chest = Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
        Transform head = Bone(HumanBodyBones.Head);
        Transform neck = Bone(HumanBodyBones.Neck) ?? head;
        Transform thighL = Bone(HumanBodyBones.LeftUpperLeg), thighR = Bone(HumanBodyBones.RightUpperLeg);

        if (chest == null || head == null || thighL == null || thighR == null)
        {
            return false;
        }

        before.Add((transform, transform.localPosition, transform.localRotation));

        foreach (Transform bone in Hips.GetComponentsInChildren<Transform>(true))
        {
            before.Add((bone, bone.localPosition, bone.localRotation));
        }

        // The animation lets go, and his hitboxes are done with.
        if (animator.TryGetComponent(out SoldierAnimationDriver driver))
        {
            GameObject held = driver.HeldInstance(driver.HeldSlot);

            if (held != null && held.activeInHierarchy && held.transform.IsChildOf(Hips))
            {
                gun = held.transform;
            }

            driver.enabled = false;
        }

        animator.enabled = false;

        foreach (Collider hitbox in GetComponentsInChildren<Collider>(true))
        {
            hitbox.enabled = false;
        }

        Vector3 right = (thighR.position - thighL.position).normalized;
        Vector3 up = (neck.position - Hips.position).normalized;
        Vector3 crown = head.position + (head.position - neck.position).normalized * 0.1f;

        Part hips = Add(Hips, 6f, thighL.position, thighR.position, 0.12f);
        Part torso = Add(chest, 8f, Vector3.Lerp(Hips.position, neck.position, 0.42f), Vector3.Lerp(chest.position, neck.position, 0.8f), 0.15f);
        Hang(torso, hips, up, right, 20f, 25f, 20f);
        Part skull = Add(head, 2.5f, crown, crown + up * 0.03f, 0.1f);
        Hang(skull, torso, up, right, 35f, 35f, 30f);

        bool whole = Limb(torso, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, -right, true)
            & Limb(torso, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, -right, true)
            & Limb(hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, right, false)
            & Limb(hips, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes, right, false);

        if (!whole)
        {
            return false;
        }

        DropGun();
        PassThroughHimself();

        // Thin limbs spin up so easily that a hard landing whips them past their
        // joints: harder to turn than their size would make them.
        foreach (Part part in parts)
        {
            part.body.inertiaTensor = Vector3.Max(part.body.inertiaTensor, Vector3.one * (part.body.mass * 0.03f));
        }

        PassThroughTheLiving();
        Moving = true;
        return true;
    }

    // Out of his hand: a box as big as it is. It stays with his body all the same.
    private void DropGun()
    {
        if (gun == null)
        {
            return;
        }

        var box = new Bounds();
        bool any = false;

        foreach (MeshFilter mesh in gun.GetComponentsInChildren<MeshFilter>())
        {
            if (mesh.sharedMesh == null || !mesh.TryGetComponent(out Renderer drawn) || !drawn.enabled)
            {
                continue;
            }

            Bounds own = mesh.sharedMesh.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = own.center + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                corner = gun.InverseTransformPoint(mesh.transform.TransformPoint(corner));
                if (any) box.Encapsulate(corner); else box = new Bounds(corner, Vector3.zero);
                any = true;
            }
        }

        if (!any)
        {
            gun = null;
            return;
        }

        gunHand = gun.parent;
        gunScale = gun.localScale;
        gun.SetParent(transform.parent != null ? transform.parent : transform, true);

        Rigidbody body = gun.gameObject.AddComponent<Rigidbody>();
        body.mass = 2f;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.6f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.maxDepenetrationVelocity = 2f;
        body.maxAngularVelocity = 14f;

        var shape = new GameObject(ShapeName) { layer = Layer };
        shape.transform.SetParent(gun, false);
        BoxCollider solid = shape.AddComponent<BoxCollider>();
        solid.center = box.center;
        solid.size = box.size * 0.85f;
        ownColliders.Add(solid);
        parts.Add(new Part { body = body, shape = shape, solid = solid });
    }

    // Of himself only what could sink into him: forearms and body, one shin and
    // the other. His gun not at all.
    private void PassThroughHimself()
    {
        for (int i = 0; i < parts.Count; i++)
        {
            for (int j = i + 1; j < parts.Count; j++)
            {
                bool forearm = (i <= 1) && (j == 4 || j == 6);
                bool shins = i == 8 && j == 10;

                if (!forearm && !shins)
                {
                    Physics.IgnoreCollision(parts[i].solid, parts[j].solid, true);
                }
            }
        }
    }

    // Upper and lower half with a hinge between, and the hand or foot as part of
    // the lower one. bends: the axis it folds about.
    private bool Limb(Part trunk, HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones endBone, HumanBodyBones tipBone, Vector3 bends, bool arm)
    {
        Transform upper = Bone(upperBone), lower = Bone(lowerBone), end = Bone(endBone), tip = Bone(tipBone);

        if (upper == null || lower == null || end == null)
        {
            return false;
        }

        Part top = Add(upper, arm ? 1.5f : 4f, upper.position, lower.position, arm ? 0.05f : 0.08f);
        Vector3 along = (lower.position - upper.position).normalized;
        Hang(top, trunk, along, bends, arm ? 35f : 15f, arm ? 65f : 50f, arm ? 55f : 25f);

        Part bottom = Add(lower, arm ? 1.2f : 2.6f, lower.position, end.position, arm ? 0.042f : 0.055f);
        Vector3 tipAt = tip != null ? tip.position : end.position + (end.position - lower.position).normalized * 0.08f;
        Shape(bottom, lower, end.position, tipAt, arm ? 0.035f : 0.045f, false);

        // Bent already: that is the hinge. Straight: the one he should have.
        Vector3 on = (end.position - lower.position).normalized;
        float bent = Vector3.Angle(along, on);
        Vector3 hinge = Vector3.Cross(along, on);

        if (bent < 12f || (!arm && Vector3.Dot(hinge, bends) < 0f))
        {
            hinge = Vector3.ProjectOnPlane(bends, along);
            bent = Vector3.SignedAngle(along, on, hinge);
        }

        if (hinge.sqrMagnitude < 0.0001f)
        {
            hinge = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.forward);
        }

        // From nearly straight to well folded, whatever it is now.
        Join(bottom, top, hinge.normalized, along, TwistLow(bent, 140f), TwistHigh(bent, 2f), 4f, 4f);
        return true;
    }

    // The joint counts its twist the other way round than AngleAxis turns.
    // Checked by SoldierAnimationSetup.RagdollsFromCommandLine, which logs any
    // knee or elbow that bends the wrong way.
    private static float TwistLow(float bent, float most) => -Mathf.Max(0f, most - bent);
    private static float TwistHigh(float bent, float least) => Mathf.Max(0f, bent - least);

    private Part Add(Transform bone, float mass, Vector3 from, Vector3 to, float radius)
    {
        Rigidbody body = bone.TryGetComponent(out Rigidbody there) ? there : bone.gameObject.AddComponent<Rigidbody>();
        body.mass = mass;
        body.isKinematic = false;
        body.useGravity = true;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.8f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.solverIterations = 24;
        body.solverVelocityIterations = 8;
        body.maxDepenetrationVelocity = 2f;
        body.maxAngularVelocity = 14f;
        body.maxLinearVelocity = 26f;

        var part = new Part { body = body };
        Shape(part, bone, from, to, radius, true);
        parts.Add(part);
        return part;
    }

    // A capsule between two points in the world, in metres whatever the rig's
    // scale. The first one of a part also hangs on to it for the ignoring.
    private void Shape(Part part, Transform bone, Vector3 from, Vector3 to, float radius, bool main)
    {
        GameObject shape = new GameObject(main ? ShapeName : ShapeName + "End");
        shape.layer = Layer;
        shape.transform.SetParent(bone, false);
        Vector3 way = to - from;
        shape.transform.SetPositionAndRotation((from + to) * 0.5f,
            way.sqrMagnitude > 0.00001f ? Quaternion.FromToRotation(Vector3.up, way) : Quaternion.identity);
        float scale = Mathf.Max(0.00001f, Mathf.Abs(bone.lossyScale.y));
        shape.transform.localScale = Vector3.one / scale;

        CapsuleCollider capsule = shape.AddComponent<CapsuleCollider>();
        capsule.radius = radius;
        capsule.height = way.magnitude + radius * 1.2f;
        ownColliders.Add(capsule);

        if (main)
        {
            part.shape = shape;
            part.solid = capsule;
        }
    }

    private static void Hang(Part part, Part from, Vector3 along, Vector3 side, float twist, float swing, float swingOther)
    {
        Join(part, from, along, side, -twist, twist, swing, swingOther);
    }

    private static void Join(Part part, Part from, Vector3 axis, Vector3 side, float low, float high, float swing, float swingOther)
    {
        Transform bone = part.body.transform;
        CharacterJoint joint = bone.gameObject.AddComponent<CharacterJoint>();
        joint.connectedBody = from.body;
        joint.anchor = Vector3.zero;
        joint.axis = bone.InverseTransformDirection(axis);
        joint.swingAxis = bone.InverseTransformDirection(Vector3.ProjectOnPlane(side, axis).normalized);
        joint.lowTwistLimit = new SoftJointLimit { limit = low };
        joint.highTwistLimit = new SoftJointLimit { limit = high };
        joint.swing1Limit = new SoftJointLimit { limit = swing };
        joint.swing2Limit = new SoftJointLimit { limit = swingOther };
        joint.enableProjection = true;
        joint.projectionDistance = 0.02f;
        joint.projectionAngle = 6f;
        joint.enablePreprocessing = false;
        joint.enableCollision = false;
        part.joint = joint;
    }

    // Nobody trips over him, and nobody shoves him: again now and then while he
    // falls, for those who come running. Only who is near, and only until he lies still
    // (Forget): whenever a man is taken away the engine goes through every pair there is, and
    // each body paired with all 64 made that 30 ms.
    private const float SparedWithin = 8f;
    private readonly HashSet<Collider> spared = new HashSet<Collider>();

    private void PassThroughTheLiving()
    {
        sparedAt = Time.time;

        foreach (Collider near in Physics.OverlapSphere(Hips.position, SparedWithin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (near.GetComponentInParent<PlayerNetworkSetup>() == null && near.GetComponentInParent<GarrisonBody>() == null)
            {
                continue;
            }

            spared.Add(near);

            foreach (Collider own in ownColliders)
            {
                Physics.IgnoreCollision(own, near, true);
            }
        }
    }

    private void Forget()
    {
        foreach (Collider other in spared)
        {
            foreach (Collider own in ownColliders)
            {
                if (other != null && own != null)
                {
                    Physics.IgnoreCollision(own, other, false);
                }
            }
        }

        spared.Clear();
    }

    private void Throw(Vector3 walking, Vector3 push, bool head, System.Random random, bool blast = false)
    {
        float Roll(float min, float max) => min + (float)random.NextDouble() * (max - min);
        bool thrown = (blast || push.magnitude > RagdollRules.BlastFar - 0.01f) && !head;
        bool lying = Mathf.Abs(parts[2].body.position.y - parts[0].body.position.y) < 0.35f;

        for (int i = 0; i < parts.Count; i++)
        {
            // Hit in the head he goes over backwards, head first and heels last.
            // A blast comes from the ground: every part its own way.
            float share = i == 2 ? 1.5f : i == 1 ? 1.2f : i <= 6 ? 1.05f : 0.45f;

            if (!head)
            {
                share = thrown ? Roll(0.8f, 1.25f) : i == 1 ? 1.3f : i >= 7 ? 0.6f : 1f;
            }

            Rigidbody body = parts[i].body;

            if (i >= Limbs)
            {
                // To the side of the hand it was in, or he would fall on top of it.
                body.linearVelocity = walking + push * 0.8f + transform.right * Roll(1.3f, 2.1f) + new Vector3(Roll(-0.3f, 0.3f), Roll(0.6f, 1.3f), Roll(-0.3f, 0.3f));
                body.angularVelocity = new Vector3(Roll(-2f, 2f), Roll(-2f, 2f), Roll(-2f, 2f));
                continue;
            }

            body.linearVelocity = walking + push * share;

            if (thrown)
            {
                body.linearVelocity += new Vector3(Roll(-1f, 1f), Roll(-1f, 1f), Roll(-1f, 1f)) * (i >= 3 ? 2f : 0.5f);
            }
        }

        // And over he goes, one way or the other, about his middle.
        if (thrown)
        {
            Vector3 flat = Vector3.ProjectOnPlane(push, Vector3.up).normalized;
            float turn = RagdollRules.Tumble((push.magnitude - RagdollRules.BlastFar) / (RagdollRules.BlastNear - RagdollRules.BlastFar));
            Vector3 spin = Vector3.Cross(Vector3.up, flat) * (random.NextDouble() < 0.65 ? turn : -turn) + Vector3.up * Roll(-2f, 2f);

            foreach (Part part in parts)
            {
                part.body.linearVelocity += Vector3.Cross(spin, part.body.worldCenterOfMass - Hips.position);
                part.body.angularVelocity = spin;
            }
        }

        // Without a push he folds at the knees rather than stand there.
        if (push.magnitude < 1f && !lying)
        {
            Vector3 forward = Vector3.Cross(parts[9].body.position - parts[7].body.position, Vector3.up).normalized;
            parts[8].body.linearVelocity -= forward * 0.8f;
            parts[10].body.linearVelocity -= forward * 0.8f;
            parts[1].body.linearVelocity += forward * Roll(-0.7f, 0.7f);
        }
    }

    // ---- Until he lies still ----

    private void FixedUpdate()
    {
        if (Moving && !led && !staged && Time.time - sparedAt > 0.25f)
        {
            PassThroughTheLiving();
        }

        Step(Time.fixedDeltaTime);
    }

    private float sparedAt;
    private int throws;

    // Limp again, as he lies.
    private void Wake()
    {
        age = 0f;
        still = 0f;
        settling = 0f;

        // Something has hit him here. The one that leads will say what comes of
        // it; what it sent before that is out of date.
        if (Number != 0)
        {
            deafUntil = Time.time + BodyPoseRules.DeafAfterThrow;

            if (!Moving)
            {
                lay = PoseNow();
            }

            LetGo();
            frames.Clear();
        }

        if (Moving || parts.Count == 0)
        {
            return;
        }

        Loosen();
    }

    private void Loosen()
    {
        Moving = true;

        foreach (Collider shape in ownColliders)
        {
            shape.enabled = true;
        }

        foreach (Part part in parts)
        {
            part.body.isKinematic = false;
            part.body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        PassThroughHimself();
        PassThroughTheLiving();
    }

    // For good: nothing moves him any more.
    public void Bury()
    {
        led = false;
        frames.Clear();

        if (Moving)
        {
            Rest();
        }

        TakeApart();
    }

    // The set-up tool's preview steps it by hand.
    public void Step(float seconds)
    {
        if (!Moving || led)
        {
            return;
        }

        age += seconds;
        float fastest = 0f;

        foreach (Part part in parts)
        {
            if (part.body == null)
            {
                Moving = false;
                return;
            }

            fastest = Mathf.Max(fastest, part.body.linearVelocity.magnitude);

        }

        // Down and nearly still: no twitching on and on.
        settling = parts[0].body.linearVelocity.sqrMagnitude < 0.36f && age > 0.6f ? settling + seconds : 0f;

        foreach (Part part in parts)
        {
            part.body.linearDamping = Mathf.Lerp(0.05f, 3f, settling / 1.5f);
            part.body.angularDamping = Mathf.Lerp(0.8f, 8f, settling / 1.5f);
        }

        LiftOutOfTheGround();
        still = fastest < RagdollRules.RestSpeed ? still + seconds : 0f;

        if (still >= RagdollRules.RestSeconds || age >= RagdollRules.MaxSeconds)
        {
            Rest();

            // Nothing came from the one that leads: he was not moved there, or it
            // was said before. Back to how he lies for everyone else.
            if (Number != 0 && !BodySync.Leads && frames.Count == 0 && lay != null)
            {
                BodyPoseRules.Pose back = lay;
                lay = null;
                deafUntil = 0f;
                back.Last = true;
                Lead(back, Time.time);
            }
        }
    }

    // ---- Led by another screen (BodySync) ----

    private readonly List<BodyPoseRules.Pose> frames = new List<BodyPoseRules.Pose>();
    private bool led;
    private float clock;       // what to take from the time here to be at the time there, a little behind
    private float heardAt, deafUntil, easeFrom, easeSeconds;
    private float newestSent = float.MinValue;
    private BodyPoseRules.Pose lay;
    private readonly BodyPoseRules.Pose shown = new BodyPoseRules.Pose();
    private Vector3 hipsOff, gunOff;
    private readonly Quaternion[] turnsOff = new Quaternion[Limbs + 1];

    private bool HasGunPart => parts.Count > Limbs && parts[Limbs].body != null;

    // How he is right now. Null = there is nothing left of him to send.
    public BodyPoseRules.Pose PoseNow()
    {
        if (parts.Count < Limbs || Hips == null)
        {
            return null;
        }

        var pose = new BodyPoseRules.Pose { HasGun = HasGunPart };
        Set(pose.At, Hips.position);

        for (int i = 0; i < Limbs + (pose.HasGun ? 1 : 0); i++)
        {
            Quaternion turn = parts[i].body.transform.rotation;
            pose.Turns[i * 4] = turn.x;
            pose.Turns[i * 4 + 1] = turn.y;
            pose.Turns[i * 4 + 2] = turn.z;
            pose.Turns[i * 4 + 3] = turn.w;
        }

        if (pose.HasGun)
        {
            Set(pose.GunAt, parts[Limbs].body.transform.position);
        }

        return pose;
    }

    private static void Set(float[] into, Vector3 at)
    {
        into[0] = at.x;
        into[1] = at.y;
        into[2] = at.z;
    }

    private static Vector3 At(float[] from) => new Vector3(from[0], from[1], from[2]);
    private static Quaternion Turn(BodyPoseRules.Pose pose, int part) =>
        new Quaternion(pose.Turns[part * 4], pose.Turns[part * 4 + 1], pose.Turns[part * 4 + 2], pose.Turns[part * 4 + 3]);

    // The next moment of him, as he is where the falling counts.
    public void Lead(BodyPoseRules.Pose pose, float now)
    {
        if (parts.Count < Limbs)
        {
            return; // the mud has him
        }

        if (now < deafUntil)
        {
            // Unless nothing newer comes.
            if (pose.Last)
            {
                lay = pose;
            }

            return;
        }

        float asOf = now - pose.SentAt + BodyPoseRules.PlayBehind;

        // Another clock: another one leads now.
        if (frames.Count > 0 && Mathf.Abs(asOf - clock) > 2f)
        {
            frames.Clear();
        }

        // Overtaken on the way (or, two seconds and more, by another's clock).
        if (pose.SentAt <= newestSent && pose.SentAt > newestSent - 2f)
        {
            return;
        }

        newestSent = pose.SentAt;

        clock = frames.Count == 0 ? asOf : Mathf.Lerp(clock, asOf, 0.1f);
        frames.Add(pose);
        heardAt = now;
    }

    // Once a frame on every screen but the one that leads.
    public void Follow(float now)
    {
        if (frames.Count == 0)
        {
            return;
        }

        BodyPoseRules.Pose newest = frames[frames.Count - 1];
        float at = now - clock;

        if (!led)
        {
            // Falls on by himself until the first of them is due.
            if (at < frames[0].SentAt || parts.Count < Limbs)
            {
                return;
            }

            TakeOver(at, now);
        }

        if (!newest.Last && now - heardAt > BodyPoseRules.GivenUpAfter)
        {
            LetGo();
            frames.Clear();
            return;
        }

        while (frames.Count > 2 && frames[1].SentAt <= at)
        {
            frames.RemoveAt(0);
        }

        Sample(at);
        float off = 1f - Mathf.SmoothStep(0f, 1f, (now - easeFrom) / easeSeconds);
        Hips.position = At(shown.At) + hipsOff * off;

        for (int i = 0; i < parts.Count; i++)
        {
            bool gunPart = i >= Limbs;

            if (gunPart && !shown.HasGun)
            {
                continue;
            }

            Transform bone = parts[i].body.transform;
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turnsOff[i], off) * Turn(shown, i);

            if (gunPart)
            {
                bone.position = At(shown.GunAt) + gunOff * off;
            }
        }

        if (newest.Last && at >= newest.SentAt && off <= 0f)
        {
            led = false;
            lay = null;
            frames.Clear();
            Rest();
        }
    }

    // Out of the hands of the physics here, from where it has him.
    private void TakeOver(float at, float now)
    {
        led = true;
        Moving = true;
        Forget();

        foreach (Part part in parts)
        {
            part.body.interpolation = RigidbodyInterpolation.None;
            part.body.isKinematic = true;
        }

        foreach (Collider shape in ownColliders)
        {
            shape.enabled = false;
        }

        Sample(at);
        hipsOff = Hips.position - At(shown.At);

        for (int i = 0; i < parts.Count; i++)
        {
            if (i < Limbs || shown.HasGun)
            {
                turnsOff[i] = parts[i].body.transform.rotation * Quaternion.Inverse(Turn(shown, i));
            }
        }

        gunOff = HasGunPart && shown.HasGun ? parts[Limbs].body.transform.position - At(shown.GunAt) : Vector3.zero;
        easeFrom = now;
        easeSeconds = BodyPoseRules.EaseSeconds(hipsOff.magnitude);
    }

    // Him at a moment between two that have come.
    private void Sample(float at)
    {
        int next = 0;

        while (next < frames.Count - 1 && frames[next].SentAt < at)
        {
            next++;
        }

        BodyPoseRules.Pose b = frames[next], a = next > 0 ? frames[next - 1] : b;
        float share = b.SentAt > a.SentAt ? Mathf.Clamp01((at - a.SentAt) / (b.SentAt - a.SentAt)) : 1f;
        Set(shown.At, Vector3.Lerp(At(a.At), At(b.At), share));
        shown.HasGun = HasGunPart && b.HasGun;

        if (shown.HasGun)
        {
            Set(shown.GunAt, Vector3.Lerp(At(a.HasGun ? a.GunAt : b.GunAt), At(b.GunAt), share));
        }

        for (int i = 0; i < Limbs + (shown.HasGun ? 1 : 0); i++)
        {
            Quaternion turn = Quaternion.Slerp(Turn(i < Limbs || a.HasGun ? a : b, i), Turn(b, i), share);
            shown.Turns[i * 4] = turn.x;
            shown.Turns[i * 4 + 1] = turn.y;
            shown.Turns[i * 4 + 2] = turn.z;
            shown.Turns[i * 4 + 3] = turn.w;
        }
    }

    // Back to the physics here, as fast as he was going.
    public void LetGo()
    {
        if (!led)
        {
            return;
        }

        Vector3 speed = Vector3.zero;

        if (frames.Count > 1)
        {
            BodyPoseRules.Pose a = frames[frames.Count - 2], b = frames[frames.Count - 1];
            speed = Vector3.ClampMagnitude((At(b.At) - At(a.At)) / Mathf.Max(0.02f, b.SentAt - a.SentAt), 20f);
        }

        led = false;
        age = 0f;
        still = 0f;
        settling = 0f;
        Loosen();

        foreach (Part part in parts)
        {
            part.body.linearVelocity = speed;
        }
    }

    private void LiftOutOfTheGround()
    {
        Terrain terrain = Terrain.activeTerrain;

        if (terrain == null || FortificationManager.InADugout(Hips.position, out _))
        {
            return;
        }

        float under = terrain.SampleHeight(Hips.position) + terrain.transform.position.y - Hips.position.y;

        if (under > 0.3f)
        {
            foreach (Part part in parts)
            {
                part.body.position += Vector3.up * (under + 0.2f);
                part.body.linearVelocity = Vector3.zero;
            }
        }
    }

    // Stays as he lies, and the rig's root comes to him: distances (what is
    // drawn, the ground he lies on) are measured from there.
    private void Rest()
    {
        Moving = false;
        Forget();

        foreach (Part part in parts)
        {
            part.body.interpolation = RigidbodyInterpolation.None;
            part.body.isKinematic = true;
        }

        foreach (Collider shape in ownColliders)
        {
            shape.enabled = false;
        }

        Vector3 at = Hips.position;
        Quaternion turn = Hips.rotation;
        transform.position = new Vector3(at.x, transform.position.y, at.z);
        Hips.SetPositionAndRotation(at, turn);
    }

    private void TakeApart()
    {
        foreach (Part part in parts)
        {
            if (part.joint != null)
            {
                DestroyImmediate(part.joint);
            }
        }

        foreach (Part part in parts)
        {
            if (part.body != null)
            {
                DestroyImmediate(part.body);
            }
        }

        foreach (Collider shape in ownColliders)
        {
            if (shape != null)
            {
                DestroyImmediate(shape.gameObject);
            }
        }

        parts.Clear();
        ownColliders.Clear();
    }

    public bool Owns(Collider shape) => ownColliders.Contains(shape);

    // On his feet again (a garrison post manned anew): bones as they were, and
    // the animation has him back.
    public void Stop()
    {
        Moving = false;
        led = false;
        frames.Clear();
        TakeApart();

        if (gun != null && gunHand != null)
        {
            gun.SetParent(gunHand, true);
            gun.localScale = gunScale;
        }

        foreach (var (bone, position, rotation) in before)
        {
            if (bone != null)
            {
                bone.SetLocalPositionAndRotation(position, rotation);
            }
        }

        if (animator != null)
        {
            animator.enabled = true;

            if (animator.TryGetComponent(out SoldierAnimationDriver driver))
            {
                driver.enabled = true;
            }
        }

        DestroyImmediate(this);
    }
}
