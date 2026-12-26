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
// What an elite wears counts as well, on his head as his head and anywhere else as an arm does (the user: their hurtboxes have to work): a
// third of what one sees of the Flame Trooper is his cloak and his tank, and bullets went through
// both. Plates, helmets, hoods and capes are felt out on their plain models, only when nothing else
// of him was struck. Not what only hangs on him: bags, grenades, spikes, bits of net.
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
        public BodyPart part;
    }

    private static readonly List<SoldierHitboxes> all = new List<SoldierHitboxes>();

    private sealed class Shape
    {
        public Vector3[] points;
        public int[] triangles;
        public BoneWeight[] weights;
        public Matrix4x4[] binds;
    }

    private sealed class Worn
    {
        public Transform piece;
        public Renderer look;
        public Shape shape;
        public Transform[] bones; // cloth; null = it is stiff
        public bool onHead;       // stiff: all of it
        public bool[] headBones;  // cloth: whatever hangs on one of these
        public Vector3[] posed;
        public Vector3 middle;
        public float round = -1f;
        public int posedAt = -1;
    }

    private static readonly string[] Loose = { "Spike", "Grenade Rack", "Haversacks", "Low Belts", "Net " };
    private static readonly Dictionary<Mesh, Shape> shapes = new Dictionary<Mesh, Shape>();
    private static int moved;

    // Only for whoever poses him more than once in a frame (the set-up tool).
    public static void Moved() => moved++;

    private readonly List<Worn> worn = new List<Worn>();
    private readonly List<Part> parts = new List<Part>();
    private Collider body;
    private Transform hips, head;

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
        boxes.head = animator.GetBoneTransform(HumanBodyBones.Head);

        // Measured from the skin on each bone, in the bone's own metres; both sides'
        // soldiers are built alike.
        void Add(HumanBodyBones bone, Vector3 from, Vector3 to, float radius, BodyPart part)
        {
            Transform on = animator.GetBoneTransform(bone);
            if (on != null) boxes.parts.Add(new Part { bone = on, from = from, to = to, radius = radius, part = part });
        }

        Add(HumanBodyBones.Neck, new Vector3(0f, 0.03f, 0.02f), new Vector3(0f, 0.11f, 0.075f), 0.065f, BodyPart.Chest);
        Add(HumanBodyBones.UpperChest, new Vector3(-0.09f, 0.11f, 0.01f), new Vector3(0.09f, 0.11f, 0.01f), 0.115f, BodyPart.Chest);
        Add(HumanBodyBones.Chest, new Vector3(-0.045f, 0.02f, 0.02f), new Vector3(0.045f, 0.02f, 0.02f), 0.135f, BodyPart.Chest);
        Add(HumanBodyBones.Spine, new Vector3(-0.045f, 0.03f, 0.02f), new Vector3(0.045f, 0.03f, 0.02f), 0.135f, BodyPart.Belly);
        Add(HumanBodyBones.Hips, new Vector3(-0.055f, -0.03f, -0.005f), new Vector3(0.055f, -0.03f, -0.005f), 0.13f, BodyPart.Belly);

        foreach (bool left in new[] { true, false })
        {
            float out1 = left ? 1f : -1f;
            Add(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, new Vector3(-0.012f * out1, 0.03f, 0.006f), new Vector3(-0.012f * out1, 0.2f, 0.006f), 0.07f, BodyPart.Limb);
            Add(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, new Vector3(-0.006f * out1, 0.03f, -0.006f), new Vector3(-0.006f * out1, 0.29f, -0.006f), 0.048f, BodyPart.Limb);
            Add(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, new Vector3(0f, 0.02f, 0.015f), new Vector3(0f, 0.12f, 0.015f), 0.045f, BodyPart.Limb);
            Add(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, new Vector3(0f, 0.04f, -0.008f), new Vector3(0f, 0.36f, -0.012f), 0.095f, BodyPart.Limb);
            Add(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, new Vector3(0.006f * out1, 0.03f, -0.012f), new Vector3(0.006f * out1, 0.36f, -0.012f), 0.062f, BodyPart.Limb);
            Add(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0.19f, 0.015f), 0.052f, BodyPart.Limb);
        }

        boxes.WearAll();
        return boxes;
    }

    // Once he is dressed as an elite (SoldierKit.DressElite).
    public void WearAll()
    {
        worn.Clear();

        foreach (Transform piece in GetComponentsInChildren<Transform>(true))
        {
            if (!piece.name.StartsWith(SoldierKit.EliteName) || System.Array.Exists(Loose, l => piece.name.StartsWith(SoldierKit.EliteName + l)))
            {
                continue;
            }

            // Its plain one, for afar.
            LODGroup levels = piece.GetComponentInChildren<LODGroup>(true);
            LOD[] all = levels != null ? levels.GetLODs() : null;
            Renderer[] looks = all != null && all.Length > 0 ? all[all.Length - 1].renderers : piece.GetComponentsInChildren<Renderer>(true);

            foreach (Renderer look in looks)
            {
                if (look == null || look is ParticleSystemRenderer) continue;
                SkinnedMeshRenderer cloth = look as SkinnedMeshRenderer;
                Mesh mesh = cloth != null ? cloth.sharedMesh : look.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) continue;

                if (!shapes.TryGetValue(mesh, out Shape shape))
                {
                    shapes[mesh] = shape = new Shape { points = mesh.vertices, triangles = mesh.triangles, weights = cloth != null ? mesh.boneWeights : null, binds = cloth != null ? mesh.bindposes : null };
                }

                worn.Add(new Worn
                {
                    piece = piece, look = look, shape = shape, bones = cloth != null ? cloth.bones : null,
                    onHead = cloth == null && head != null && piece.IsChildOf(head),
                    headBones = cloth != null ? System.Array.ConvertAll(cloth.bones, b => b != null && head != null && b.IsChildOf(head)) : null
                });
            }
        }
    }

    // A ray and all he wears; nearest = how far it is, onHead = what it struck is on his head.
    private bool StrikeWorn(Ray ray, ref float nearest, ref Vector3 normal, out bool onHead)
    {
        bool any = false;
        onHead = false;

        foreach (Worn one in worn)
        {
            // His helmet may be lying somewhere by now.
            if (one.piece == null || one.look == null || !one.look.enabled || !one.look.gameObject.activeInHierarchy || !one.piece.IsChildOf(transform)
                || (one.bones == null && !one.look.bounds.IntersectRay(ray)))
            {
                continue;
            }

            Shape shape = one.shape;
            Pose(one);
            Vector3[] posed = one.posed;
            Vector3 off = one.middle - ray.origin;
            if ((off - ray.direction * Vector3.Dot(off, ray.direction)).sqrMagnitude > one.round * one.round) continue;

            for (int i = 0; i < shape.triangles.Length; i += 3)
            {
                Vector3 a = posed[shape.triangles[i]], b = posed[shape.triangles[i + 1]], c = posed[shape.triangles[i + 2]];

                if (HitboxRules.RayTriangle(To(ray.origin), To(ray.direction), To(a), To(b), To(c), out float at) && at < nearest)
                {
                    nearest = at;
                    normal = Vector3.Cross(b - a, c - a).normalized;
                    if (Vector3.Dot(normal, ray.direction) > 0f) normal = -normal;
                    onHead = one.bones == null ? one.onHead : one.headBones[shape.weights[shape.triangles[i]].boneIndex0];
                    any = true;
                }
            }
        }

        return any;
    }

    // Where every corner of it is, once a frame however many pellets come.
    private static void Pose(Worn one)
    {
        int now = Time.frameCount * 64 + moved;

        if (one.posedAt == now)
        {
            return;
        }

        one.posedAt = now;
        Shape shape = one.shape;
        Vector3[] posed = one.posed ??= new Vector3[shape.points.Length];

        if (one.bones == null)
        {
            Matrix4x4 lies = one.look.transform.localToWorldMatrix;
            for (int i = 0; i < shape.points.Length; i++) posed[i] = lies.MultiplyPoint3x4(shape.points[i]);
        }
        else
        {
            for (int i = 0; i < shape.points.Length; i++)
            {
                BoneWeight w = shape.weights[i];
                Vector3 p = shape.points[i];
                posed[i] = Held(one, w.boneIndex0, p) * w.weight0;
                if (w.weight1 > 0f) posed[i] += Held(one, w.boneIndex1, p) * w.weight1;
                if (w.weight2 > 0f) posed[i] += Held(one, w.boneIndex2, p) * w.weight2;
                if (w.weight3 > 0f) posed[i] += Held(one, w.boneIndex3, p) * w.weight3;
            }
        }

        var about = new Bounds(posed[0], Vector3.zero);
        for (int i = 1; i < shape.points.Length; i++) about.Encapsulate(posed[i]);
        one.middle = about.center;
        one.round = about.extents.magnitude;
    }

    private static Vector3 Held(Worn one, int bone, Vector3 point) => one.bones[bone].TransformPoint(one.shape.binds[bone].MultiplyPoint3x4(point));

    // The nearest corner of it, for those who only hear where a shot struck.
    private bool WornAt(Vector3 point)
    {
        const float near = 0.05f;

        foreach (Vector3 way in new[] { Vector3.up, Vector3.right, Vector3.forward })
        {
            float far = near * 2f;
            Vector3 normal = Vector3.zero;
            if (StrikeWorn(new Ray(point - way * near, way), ref far, ref normal, out _)) return true;
        }

        return false;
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

    // Like Physics.Raycast for a bullet or a blade, with the limbs in it. part: where he
    // is struck; None = nobody, or his head (ask the collider's own zone). A limb
    // comes back as a hit on his body's collider, at the place on the limb.
    public static bool Raycast(Ray ray, out RaycastHit hit, float range, out BodyPart part)
    {
        part = BodyPart.None;
        bool struck = Physics.Raycast(ray, out hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = struck ? hit.distance : range;
        SoldierHitboxes man = null;
        Vector3 normal = Vector3.zero;
        BodyPart struckPart = BodyPart.None;

        foreach (SoldierHitboxes one in all)
        {
            if (struck && one.body == hit.collider)
            {
                bool high = one.body.transform.InverseTransformPoint(hit.point).y > HitboxRules.ChestFrom;
                part = high ? BodyPart.Chest : BodyPart.Belly;
            }

            if (one.Counts && one.Strike(ray, nearest, out float distance, out Vector3 facing, out BodyPart on1))
            {
                nearest = distance;
                man = one;
                normal = facing;
                struckPart = on1;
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
        part = struckPart;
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

            if (one.worn.Count > 0 && one.WornAt(point)) return true;
        }

        return false;
    }

    private bool Counts => body != null && body.enabled && body.gameObject.activeInHierarchy;

    public bool Strike(Ray ray, float range, out float distance, out Vector3 normal, out BodyPart where)
    {
        distance = range;
        normal = Vector3.zero;
        where = BodyPart.None;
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
                where = part.part;
                any = true;
            }
        }

        if (!any && worn.Count > 0 && StrikeWorn(ray, ref distance, ref normal, out bool onHead))
        {
            where = onHead ? BodyPart.Head : BodyPart.Limb;
            any = true;
        }

        return any;
    }

    private static Vec To(Vector3 v) => new Vec(v.x, v.y, v.z);
}
