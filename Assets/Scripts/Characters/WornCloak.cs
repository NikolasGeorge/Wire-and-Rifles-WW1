using UnityEngine;

// The Flame Trooper's cloak and the British elite Officer's coat: skinned to his own bones (shoulders and upper arms, chest,
// hips), its lower half on four tails of its own that hang from his hips and swing clear of
// knees, heels and the ground, and out behind him as he runs. Made by SoldierAnimationSetup.
// Cloak.cs. Look only: no collider, nothing sent; each screen reckons it from the pose.
[DefaultExecutionOrder(150)] // after SoldierAnimationDriver has posed him
public class WornCloak : MonoBehaviour
{
    public SkinnedMeshRenderer skin;

    [Tooltip("The plain one, seen from afar.")]
    public SkinnedMeshRenderer afar;

    [Tooltip("The bones of the mesh, in its order; the tails come after them.")]
    public HumanBodyBones[] bones = new HumanBodyBones[0];

    [Tooltip("In the axes of his hips: where each tail hangs from.")]
    public Vector3[] tailAt = new Vector3[0];

    [Tooltip("Which way is off him (x his right, y up, z ahead).")]
    public Vector3[] tailOut = new Vector3[0];

    [Tooltip("His hips' axes to those (from how he stood when it was made).")]
    public Quaternion upright = Quaternion.identity;

    [Tooltip("From the hips to the hem, in metres.")]
    public float length = 0.5f;

    private const float FurthestBack = 0.36f; // the sine of 21 degrees
    private const float Widest = 72f, AtRest = 3f, Limp = 22f, Rise = 16f, Fall = 5f;

    [Tooltip("Where his arms hang from, in the chest's own axes: the cloth behind them goes back with them, never forward.")]
    public Vector3[] armAt = new Vector3[0];

    [Tooltip("From the chest's axes to his as he stands.")]
    public Quaternion chestUpright = Quaternion.identity;

    [SerializeField, HideInInspector] private Transform chest;
    [SerializeField, HideInInspector] private Transform[] backs = new Transform[0], arms = new Transform[0];
    [SerializeField, HideInInspector] private Animator man;
    [SerializeField, HideInInspector] private Transform hips;
    [SerializeField, HideInInspector] private Transform[] tails = new Transform[0], legs = new Transform[0];
    private readonly float[] swung = new float[8];
    private Vector3 before;

    // On him, once he is dressed.
    public void Fit(Animator animator)
    {
        man = animator;
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        tails = new Transform[tailAt.Length];
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        if (chest == null) chest = hips;
        backs = new Transform[armAt.Length];
        arms = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
            animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
        };
        var all = new Transform[bones.Length + tails.Length + backs.Length];

        for (int i = 0; i < bones.Length; i++)
        {
            all[i] = animator.GetBoneTransform(bones[i]);
            if (all[i] == null) all[i] = hips;
        }

        for (int i = 0; i < tails.Length; i++)
        {
            tails[i] = Tail(hips, tailAt[i], upright, i);
            all[bones.Length + i] = tails[i];
        }

        for (int i = 0; i < backs.Length; i++)
        {
            backs[i] = Tail(chest, armAt[i], chestUpright, tails.Length + i);
            all[bones.Length + tails.Length + i] = backs[i];
        }

        legs = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
            animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot),
        };

        skin.bones = all;
        skin.rootBone = hips;

        if (afar != null)
        {
            afar.bones = all;
            afar.rootBone = hips;
        }

        before = hips.position;
        Settle(Vector3.zero, 0f);
    }

    public static Transform Tail(Transform hips, Vector3 at, Quaternion upright, int number)
    {
        Transform tail = new GameObject("CloakTail" + number).transform;
        tail.SetParent(hips, false);
        tail.localPosition = at;
        tail.localRotation = upright;
        return tail;
    }

    private void LateUpdate()
    {
        if (hips == null || (!skin.isVisible && (afar == null || !afar.isVisible)))
        {
            return;
        }

        float time = Time.deltaTime;

        if (time > 0f)
        {
            Vector3 speed = (hips.position - before) / time;
            before = hips.position;
            Settle(speed.sqrMagnitude < 400f ? speed : Vector3.zero, time);
        }
    }

    // How far each tail hangs off him now. time 0 = at once.
    public void Settle(Vector3 speed, float time)
    {
        if (hips == null)
        {
            return;
        }

        for (int i = 0; i < backs.Length; i++)
        {
            Quaternion breast = chest.rotation * chestUpright;
            Vector3 arm = Quaternion.Inverse(breast) * (arms[i * 2 + 1].position - arms[i * 2].position).normalized;

            // He does not swing his arms far back in it, or they would come out through it.
            if (arm.z < -FurthestBack && man != null && man.enabled)
            {
                Vector2 rest = new Vector2(arm.x, arm.y).normalized * Mathf.Sqrt(1f - FurthestBack * FurthestBack);
                var held = new Vector3(rest.x, rest.y, -FurthestBack);
                arms[i * 2].rotation = Quaternion.FromToRotation(breast * arm, breast * held) * arms[i * 2].rotation;
                arm = held;
            }

            backs[i].rotation = breast * Quaternion.AngleAxis(Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-arm.z, 0f, 1f)) * Mathf.Rad2Deg, 0f, 80f), Vector3.right);
        }

        Quaternion body = hips.rotation * upright;
        Vector3 up = body * Vector3.up;
        // Dead he is a ragdoll and his animator off: it hangs as he does.
        bool standing = up.y > 0.55f, dead = man == null || !man.enabled;
        float ground = Mathf.Min(legs[2].position.y, legs[3].position.y) - 0.09f;
        speed.y = 0f;

        for (int i = 0; i < tails.Length; i++)
        {
            Vector3 at = hips.TransformPoint(tailAt[i]), off = body * tailOut[i];
            float turn = AtRest;

            if (standing && dead)
            {
                turn = Mathf.Clamp(Mathf.Atan2(-off.y, up.y) * Mathf.Rad2Deg, AtRest, Limp);
            }
            else if (standing)
            {
                for (int leg = 0; leg < legs.Length; leg++)
                {
                    turn = Mathf.Max(turn, Clear(legs[leg].position - at, off, up, leg < 2 ? 0.09f : 0.075f));
                }

                float high = at.y - ground - 0.09f;
                if (high < length) turn = Mathf.Max(turn, Mathf.Acos(Mathf.Clamp01(high / length)) * Mathf.Rad2Deg);

                float with = Mathf.Clamp(-Vector3.Dot(speed, off), 0f, 6f);
                turn += with * 3.2f + Mathf.Sin(Time.time * 9f + i * 1.9f) * with * 0.5f;
            }

            turn = Mathf.Clamp(turn, 0f, Widest);
            swung[i] = time <= 0f ? turn : Mathf.Lerp(swung[i], turn, 1f - Mathf.Exp(-(turn > swung[i] ? Rise : Fall) * time));
            float rad = swung[i] * Mathf.Deg2Rad;
            tails[i].rotation = Quaternion.FromToRotation(-up, -up * Mathf.Cos(rad) + off * Mathf.Sin(rad)) * body;
        }
    }

    // How far it must swing for a knee or heel to stay inside it.
    private float Clear(Vector3 to, Vector3 off, Vector3 up, float room)
    {
        float away = Vector3.Dot(to, off), down = -Vector3.Dot(to, up), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(up, off)));

        return aside > 0.3f || down < 0.05f || away * away + down * down > (length + 0.05f) * (length + 0.05f) ? 0f
            : Mathf.Atan2(away + room, down) * Mathf.Rad2Deg;
    }
}
