using UnityEngine;

// What a dying man sees: the view hangs on his head as he falls, is thrown or
// tumbles. Not nailed to it, a ragdoll twitches: it goes mostly by his chest,
// follows a little behind, turns only so fast, half rights itself, and comes to
// look along his own body. DeathView drives it; the set-up tool's preview steps
// it by hand.
public sealed class DeathEye
{
    // Seconds it lags behind, and the fastest it goes, turns.
    private const float FollowSeconds = 0.02f;
    private const float TurnSeconds = 0.17f;
    private const float TurnDegreesPerSecond = 210f;

    // Of how his head turns, not his chest.
    private const float HeadShare = 0.3f;

    // How far it is drawn towards his own body, and how soon.
    private const float BodyShare = 0.62f;
    private const float BodySeconds = 0.9f;

    // Never closer to the ground or a wall.
    private const float Clearance = 0.2f;

    public Vector3 Position { get; private set; }
    public Quaternion Rotation { get; private set; }

    private readonly Transform head, chest, hips;
    private readonly Quaternion fromHead, fromChest;
    private readonly Quaternion level = Quaternion.identity; // from how he looked to straight ahead

    // Where the eye is from the middle of his head (right, up, ahead of him):
    // at first where it was, then out in front of his chest, or he would look
    // down his own neck.
    private static readonly Vector3 EyeStanding = new Vector3(0f, 0.09f, 0.1f);
    private static readonly Vector3 EyeFallen = new Vector3(0f, 0.12f, 0.27f);
    private const float StartsWithin = 0.4f;
    private readonly int solid;
    private Vector3 speed;
    private float age;

    // As he still stands, looking from there.
    public DeathEye(Animator animator, Vector3 position, Quaternion rotation, int solidLayers)
    {
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Position = position;
        Rotation = rotation;
        solid = solidLayers;

        if (Works)
        {
            fromHead = Quaternion.Inverse(head.rotation) * rotation;
            fromChest = Quaternion.Inverse(chest.rotation) * rotation;

            // His eyes and those of the model are not quite in the same place.
            level = Quaternion.Inverse(rotation) * Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            Vector3 eyes = head.position + rotation * level * EyeStanding;
            Position = Vector3.Distance(eyes, position) < StartsWithin ? eyes : position;
        }
    }

    public bool Works => head != null && chest != null && hips != null;

    public void Step(float dt)
    {
        if (!Works || dt <= 0f)
        {
            return;
        }

        age += dt;
        Quaternion wanted = Quaternion.Slerp(chest.rotation * fromChest, head.rotation * fromHead, HeadShare);
        Turn(LookAlongHimself(wanted), dt);
        Vector3 target = head.position + wanted * level * Vector3.Lerp(EyeStanding, EyeFallen, Fallen() * Mathf.Clamp01(age / BodySeconds * 2f));
        Position = Vector3.SmoothDamp(Position, target, ref speed, FollowSeconds, Mathf.Infinity, dt);
        KeepClear();
    }

    // 0 upright, 1 lying or head down.
    private float Fallen() => 1f - Mathf.Clamp01(Vector3.Dot((head.position - hips.position).normalized, Vector3.up) * 1.3f);

    private Quaternion LookAlongHimself(Quaternion wanted)
    {
        Vector3 look = wanted * Vector3.forward;
        Vector3 up = wanted * Vector3.up;
        Vector3 toFeet = hips.position - head.position;
        float fallen = Fallen();
        float share = BodyShare * fallen * Mathf.Clamp01(age / BodySeconds);

        // On his face: out over the ground ahead of him rather than into it.
        if (look.y < -0.25f && fallen > 0f)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(-toFeet, Vector3.up);

            if (ahead.sqrMagnitude > 0.01f)
            {
                look = Vector3.Slerp(look, ahead.normalized + Vector3.up * 0.1f, Mathf.InverseLerp(0.25f, 0.8f, -look.y) * fallen);
                up = Vector3.up;
            }
        }
        else
        {
            look = Vector3.Slerp(look, toFeet.normalized, share);
        }

        // Half upright again, as far as there is an upright.
        float flat = 1f - Mathf.Abs(look.normalized.y);
        up = Vector3.Slerp(up, Vector3.up, Mathf.Clamp01(0.35f + 0.5f * fallen) * flat);
        return Vector3.Cross(up, look).sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look, up) : wanted;
    }

    private void Turn(Quaternion wanted, float dt)
    {
        Quaternion eased = Quaternion.Slerp(Rotation, wanted, 1f - Mathf.Exp(-dt / TurnSeconds));
        Rotation = Quaternion.RotateTowards(Rotation, eased, TurnDegreesPerSecond * dt);
    }

    // From his chest out: what is between it and the view stops it.
    private void KeepClear()
    {
        Vector3 from = Vector3.Lerp(hips.position, chest.position, 0.7f) + Vector3.up * 0.15f;
        Vector3 way = Position - from;
        float far = way.magnitude;

        if (far > 0.01f && Hits(from, way / far, far, Clearance * 0.6f, out RaycastHit wall))
        {
            Position = from + way / far * Mathf.Max(0f, wall.distance - 0.02f);
        }

        if (Hits(Position + Vector3.up * 0.5f, Vector3.down, 0.5f + Clearance, 0f, out RaycastHit ground))
        {
            Position = new Vector3(Position.x, Mathf.Max(Position.y, ground.point.y + Clearance), Position.z);
        }
    }

    private static readonly RaycastHit[] hits = new RaycastHit[12];

    // The nearest thing that is not a man.
    private bool Hits(Vector3 from, Vector3 way, float far, float radius, out RaycastHit nearest)
    {
        int count = radius > 0f ? Physics.SphereCastNonAlloc(from, radius, way, hits, far, solid, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(from, way, hits, far, solid, QueryTriggerInteraction.Ignore);
        nearest = default;
        bool any = false;

        for (int i = 0; i < count; i++)
        {
            // Distance 0: it was in there from the start.
            if (hits[i].distance > 0f && (!any || hits[i].distance < nearest.distance)
                && hits[i].collider.GetComponentInParent<PlayerNetworkSetup>() == null && hits[i].collider.GetComponentInParent<GarrisonBody>() == null)
            {
                nearest = hits[i];
                any = true;
            }
        }

        return any;
    }
}
