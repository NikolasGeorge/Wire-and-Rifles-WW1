using System.Collections.Generic;
using UnityEngine;
using Vec = System.Numerics.Vector3;

// The parts of a soldier that his two hitboxes (HeadHitbox, BodyHitbox) leave out:
// arms, hands, legs, feet, neck, shoulders and hips. More than half of what is seen
// of him let bullets through. They are no colliders, only capsules reckoned out along
// his bones when a shot is fired: they cost nothing meanwhile, and nobody bumps into
// an arm. What strikes his head or body still does, arm in front of it or not: the
// limbs only take what would have gone past. On every other player's soldier and
// the garrison's; they count for as long as his body's hitbox is on.
//
// It also makes every soldier the same target. They are copies of the scene's practice
// dummies, and those were not: one of the Allied ones had fifteen hitboxes, the Central
// one two and a helmet that counted as his head.
public class SoldierHitboxes : MonoBehaviour
{
    private struct Part
    {
        public Transform bone;
        public Vector3 from;
        public Vector3 to;
        public float radius;
        public bool limb;
    }

    private static readonly List<SoldierHitboxes> all = new List<SoldierHitboxes>();

    private readonly List<Part> parts = new List<Part>();
    private Collider body;
    private Transform hips;

    // Nothing of him is further from his hips than this.
    private const float Reach = 1.6f;

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    public static SoldierHitboxes Fit(GameObject soldier, Animator animator)
    {
        Collider body = Alike(soldier);

        if (body == null || animator == null || !animator.isHuman || animator.GetBoneTransform(HumanBodyBones.Hips) == null)
        {
            return null;
        }

        SoldierHitboxes boxes = soldier.AddComponent<SoldierHitboxes>();
        boxes.body = body;
        boxes.hips = animator.GetBoneTransform(HumanBodyBones.Hips);

        // Measured from the skin on each bone, in the bone's own metres; both sides'
        // soldiers are built alike.
        void Add(HumanBodyBones bone, Vector3 from, Vector3 to, float radius, bool limb)
        {
            Transform on = animator.GetBoneTransform(bone);
            if (on != null) boxes.parts.Add(new Part { bone = on, from = from, to = to, radius = radius, limb = limb });
        }

        Add(HumanBodyBones.Neck, new Vector3(0f, 0.03f, 0.02f), new Vector3(0f, 0.11f, 0.075f), 0.065f, false);
        Add(HumanBodyBones.UpperChest, new Vector3(-0.09f, 0.11f, 0.01f), new Vector3(0.09f, 0.11f, 0.01f), 0.115f, false);
        Add(HumanBodyBones.Chest, new Vector3(-0.045f, 0.02f, 0.02f), new Vector3(0.045f, 0.02f, 0.02f), 0.135f, false);
        Add(HumanBodyBones.Spine, new Vector3(-0.045f, 0.03f, 0.02f), new Vector3(0.045f, 0.03f, 0.02f), 0.135f, false);
        Add(HumanBodyBones.Hips, new Vector3(-0.055f, -0.03f, -0.005f), new Vector3(0.055f, -0.03f, -0.005f), 0.13f, false);

        foreach (bool left in new[] { true, false })
        {
            float out1 = left ? 1f : -1f;
            Add(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, new Vector3(-0.012f * out1, 0.03f, 0.006f), new Vector3(-0.012f * out1, 0.2f, 0.006f), 0.07f, true);
            Add(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, new Vector3(-0.006f * out1, 0.03f, -0.006f), new Vector3(-0.006f * out1, 0.29f, -0.006f), 0.048f, true);
            Add(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, new Vector3(0f, 0.02f, 0.015f), new Vector3(0f, 0.12f, 0.015f), 0.045f, true);
            Add(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, new Vector3(0f, 0.04f, -0.008f), new Vector3(0f, 0.36f, -0.012f), 0.095f, true);
            Add(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, new Vector3(0.006f * out1, 0.03f, -0.012f), new Vector3(0.006f * out1, 0.36f, -0.012f), 0.062f, true);
            Add(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0.19f, 0.015f), 0.052f, true);
        }

        return boxes;
    }

    // Of the dummy's own hitboxes only these two stay, both sides' at one size. His body's
    // is returned.
    private static Collider Alike(GameObject soldier)
    {
        Collider body = null;

        foreach (Collider one in soldier.GetComponentsInChildren<Collider>(true))
        {
            HitboxDamageZone zone = one.GetComponentInParent<HitboxDamageZone>(true);

            // Not one of his: the box his helmet falls with (HelmetPopOff).
            if (zone == null || (one is BoxCollider && one.GetComponent<Rigidbody>() != null))
            {
                continue;
            }

            bool head = one.name == "HeadHitbox";

            if ((head || one.name == "BodyHitbox") && one is CapsuleCollider capsule)
            {
                capsule.direction = 1;
                capsule.radius = head ? 0.11f : 0.16f;
                capsule.height = head ? 0.29f : 0.75f;
                capsule.center = Vector3.zero;
                capsule.transform.SetLocalPositionAndRotation(head ? new Vector3(0f, 0.08f, -0.02f) : new Vector3(0f, -0.19f, 0f),
                    Quaternion.Euler(head ? -7f : 6f, 0f, 0f));
                capsule.transform.localScale = Vector3.one;
                zone.damageMultiplier = head ? 2f : 1f;
                zone.countsAsHeadshot = head;
                body = head ? body : capsule;
                continue;
            }

            one.enabled = false;
            if (Application.isPlaying) Destroy(one); else DestroyImmediate(one);
        }

        return body;
    }

    // Like Physics.Raycast for a bullet or a blade, with the limbs in it. share: what
    // a limb or side takes of the damage; 0 = ask the collider's own zone. A limb
    // comes back as a hit on his body's collider, at the place on the limb.
    public static bool Raycast(Ray ray, out RaycastHit hit, float range, out float share)
    {
        share = 0f;
        bool struck = Physics.Raycast(ray, out hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = struck ? hit.distance : range;
        SoldierHitboxes man = null;
        Vector3 normal = Vector3.zero;
        bool limb = false;

        foreach (SoldierHitboxes one in all)
        {
            if (one.Counts && one.Strike(ray, nearest, out float distance, out Vector3 facing, out bool onLimb))
            {
                nearest = distance;
                man = one;
                normal = facing;
                limb = onLimb;
            }
        }

        if (man == null || (struck && hit.collider.transform.IsChildOf(man.transform)))
        {
            return struck;
        }

        // The only way to have a hit with his collider in it is to hit it.
        Vector3 middle = man.body.bounds.center;

        if (!man.body.Raycast(new Ray(middle - ray.direction * 3f, ray.direction), out RaycastHit on, 6f))
        {
            return struck;
        }

        on.point = ray.GetPoint(nearest);
        on.normal = normal;
        on.distance = nearest;
        hit = on;
        share = limb ? HitboxRules.LimbDamage : 1f;
        return true;
    }

    // Is this on somebody's arm or leg? For those who only hear where a shot struck.
    public static bool At(Vector3 point)
    {
        foreach (SoldierHitboxes one in all)
        {
            if (!one.Counts || (one.hips.position - point).sqrMagnitude > Reach * Reach)
            {
                continue;
            }

            foreach (Part part in one.parts)
            {
                if (HitboxRules.ToSegment(To(point), To(part.bone.TransformPoint(part.from)), To(part.bone.TransformPoint(part.to)), out _) < part.radius + 0.08f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool Counts => body != null && body.enabled && body.gameObject.activeInHierarchy;

    public bool Strike(Ray ray, float range, out float distance, out Vector3 normal, out bool limb)
    {
        distance = range;
        normal = Vector3.zero;
        limb = false;
        Vector3 way = ray.direction;
        Vector3 to = hips.position - ray.origin;
        float along = Vector3.Dot(to, way);

        if (along < -Reach || along > range + Reach || (to - way * along).sqrMagnitude > Reach * Reach)
        {
            return false;
        }

        bool any = false;

        foreach (Part part in parts)
        {
            Vec a = To(part.bone.TransformPoint(part.from)), b = To(part.bone.TransformPoint(part.to));

            if (HitboxRules.RayCapsule(To(ray.origin), To(way), a, b, part.radius, out float at) && at < distance)
            {
                Vector3 point = ray.GetPoint(at);
                HitboxRules.ToSegment(To(point), a, b, out Vec nearest);
                normal = point - new Vector3(nearest.X, nearest.Y, nearest.Z);
                normal = normal.sqrMagnitude > 1e-6f && at > 0f ? normal.normalized : -way;
                distance = at;
                limb = part.limb;
                any = true;
            }
        }

        return any;
    }

    private static Vec To(Vector3 v) => new Vec(v.x, v.y, v.z);
}
