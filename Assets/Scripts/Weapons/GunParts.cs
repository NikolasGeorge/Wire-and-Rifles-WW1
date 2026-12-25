using UnityEngine;

// What moves on a held gun, and what the left hand brings up to it: the bolt
// and the magazine are parts of some models, the clip or shell in his hand is
// made here. On the model itself, in first person and on the soldier others
// see alike; both pose it from the same HeldPose.
public sealed class GunParts : MonoBehaviour
{
    private struct Part
    {
        public Transform transform;
        public Vector3 position;
        public Quaternion rotation;
    }

    // More than one where the model has a mesh per distance.
    private Part[] bolt, magazine, pump;
    private Part[][] moving; // by WeaponVisuals.HandGrips.moving
    private float shotAt = -10f;

    // 1 = a machine gun's bipod is down.
    public float Legs { get; set; }

    // The set-up tool's pictures.
    public static float PreviewKick;

    // Fired: what the shot drives moves.
    public void Shot()
    {
        shotAt = Time.time;
        shots++;
    }

    private int shots;
    private GameObject round;

    public static GunParts Of(Transform model, WeaponVisuals.HandGrips grips)
    {
        bool known = model.TryGetComponent(out GunParts parts);

        if (known && parts.bolt != null)
        {
            return parts;
        }

        // A copy of a soldier has the component without what it had found.
        if (known && model.Find("Round") is Transform copied)
        {
            copied.name = "Old round";
            copied.gameObject.SetActive(false);
        }

        parts = known ? parts : model.gameObject.AddComponent<GunParts>();
        parts.bolt = Find(model, grips.boltPart);
        parts.magazine = Find(model, grips.magPart);
        parts.pump = Find(model, grips.pumpPart);
        parts.moving = System.Array.ConvertAll(grips.moving ?? new WeaponVisuals.MovingPart[0], part => Find(model, part.name, true));

        if (grips.round != null)
        {
            GameObject round = Instantiate(grips.round, model);
            round.name = "Round";
            round.SetActive(false);
            float scale = Mathf.Max(1e-4f, Mathf.Abs(model.lossyScale.x));
            round.transform.localScale = Vector3.one * (grips.roundScale / scale);
            Renderer like = model.GetComponentInChildren<Renderer>(true);

            foreach (Transform part in round.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.layer = model.gameObject.layer;

                if (like != null && part.TryGetComponent(out Renderer renderer))
                {
                    renderer.shadowCastingMode = like.shadowCastingMode;
                }

                if (part.TryGetComponent(out Collider solid))
                {
                    if (Application.isPlaying) Destroy(solid); else DestroyImmediate(solid);
                }
            }

            parts.round = round;
        }

        return parts;
    }

    private static Part[] Find(Transform model, string name, bool whole = false)
    {
        var found = new System.Collections.Generic.List<Part>();

        if (!string.IsNullOrEmpty(name))
        {
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                // What hangs on such a part goes with it.
                if (whole ? part.name == name || part.name.StartsWith(name + "_LOD") : part.name.StartsWith(name) && !part.parent.name.StartsWith(name))
                {
                    found.Add(new Part { transform = part, position = part.localPosition, rotation = part.localRotation });
                }
            }
        }

        return found.ToArray();
    }

    // Shut and loaded, nothing in the hand: put away or let go halfway.
    public static void Settle(GameObject soldierOrGun)
    {
        foreach (GunParts parts in soldierOrGun.GetComponentsInChildren<GunParts>(true))
        {
            if (parts.bolt == null)
            {
                continue;
            }

            foreach (Part part in parts.bolt)
            {
                if (part.transform != null) part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
            }

            foreach (Part part in parts.magazine)
            {
                if (part.transform != null) part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
            }

            foreach (Part part in parts.pump)
            {
                if (part.transform != null) part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
            }

            foreach (Part[] one in parts.moving)
            {
                foreach (Part part in one)
                {
                    if (part.transform != null) part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
                }
            }

            parts.shotAt = -10f;
            parts.Legs = 0f;

            if (parts.round != null)
            {
                parts.round.SetActive(false);
            }
        }
    }

    // How far the bolt handle has moved, in the gun's own frame.
    public static Vector3 BoltShift(HeldPose pose, WeaponVisuals.HandGrips g, float scale, float travel)
    {
        travel = g.boltTravel > 0f ? g.boltTravel : travel;
        Vector3 handle = Quaternion.Inverse(g.Frame(Quaternion.identity)) * (g.boltPoint - g.boltAxis) * scale;
        return Quaternion.AngleAxis(BoltTurn * pose.boltLift, Vector3.forward) * handle - handle + Vector3.back * (travel * pose.boltPull);
    }

    // The left hand bone turned so that the fingers point one way and the palm
    // faces another (measured on the soldier rig: y along the fingers, z out of
    // the palm, x towards the thumb).
    public static Quaternion LeftHandTurn(Vector3 fingers, Vector3 palm)
    {
        return Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers), fingers);
    }

    // The left hand bone at the loading point. push: 0 to 1, home.
    private static void AtLoad(WeaponVisuals.HandGrips g, Transform model, float travel, float push, out Vector3 position, out Quaternion rotation)
    {
        travel = g.loadTravel > 0f ? g.loadTravel : travel;
        float scale = Mathf.Max(1e-4f, model.lossyScale.x);
        WeaponVisuals.HandGrips.Hand(g.loadPoint + g.loadPush.normalized * (travel / scale * push), g.loadOffset, g.loadEuler,
            model.position, model.rotation, scale, out position, out rotation);
    }

    // From where the left hand rests, by way of the pouch, to the loading point
    // and back, as far as the reload has got.
    public static void LeftHand(HeldPose pose, WeaponVisuals.HandGrips g, Transform model, float travel,
        Vector3 pouch, Quaternion pouchTurn, ref Vector3 position, ref Quaternion rotation)
    {
        if (!g.load)
        {
            return;
        }

        if (pose.leftToPouch > 0.001f)
        {
            position = Vector3.Lerp(position, pouch, pose.leftToPouch);
            rotation = Quaternion.Slerp(rotation, pouchTurn, pose.leftToPouch);
        }

        if (pose.leftToLoad > 0.001f)
        {
            AtLoad(g, model, travel, pose.loadPush, out Vector3 load, out Quaternion loadTurn);
            position = Vector3.Lerp(position, load, pose.leftToLoad);
            rotation = Quaternion.Slerp(rotation, loadTurn, pose.leftToLoad);
        }
    }

    // Reaches for it, and eases the hand round what it holds towards the forearm
    // where the wrist would bend further than one can.
    public static void ReachLeft(Transform upper, Transform lower, Transform hand, Vector3 position, Quaternion rotation, float weight, float busy)
    {
        SoldierAnimationDriver.SolveTwoBone(upper, lower, hand, position, rotation, weight);

        for (int i = 0; i < 2 && busy > 0.01f; i++)
        {
            Vector3 fingers = hand.rotation * Vector3.up;
            Vector3 forearm = hand.position - lower.position;
            float bend = Vector3.Angle(fingers, forearm);

            if (bend <= WristLimit)
            {
                return;
            }

            Quaternion eased = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fingers, forearm), (bend - WristLimit) / bend * busy) * rotation;
            position += rotation * LeftHold - eased * LeftHold;
            rotation = eased;
            SoldierAnimationDriver.SolveTwoBone(upper, lower, hand, position, rotation, weight);
        }
    }

    // Turns the arm about the line from shoulder to hand till the elbow lies towards `to`; the hand stays as it is.
    public static void SwingElbow(Transform upper, Transform lower, Transform hand, Vector3 to, float weight)
    {
        Vector3 line = (hand.position - upper.position).normalized, elbow = Vector3.ProjectOnPlane(lower.position - upper.position, line), there = Vector3.ProjectOnPlane(to, line);
        if (weight <= 0f || elbow.sqrMagnitude < 1e-6f || there.sqrMagnitude < 1e-6f) return;
        Quaternion held = hand.rotation;
        upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, there, line) * weight, line) * upper.rotation;
        hand.rotation = held;
    }

    // Over the gun to a handle on top of it: the elbow out to `to`, the forearm above, the wrist bent no
    // further than one can; half of the hand's turn is taken by the forearm. over: 0 = the arm as it is.
    public static void ReachOver(Transform upper, Transform lower, Transform hand, Vector3 position, Quaternion rotation, Vector3 to, float weight, float over)
    {
        Quaternion before = Quaternion.Inverse(lower.rotation) * hand.rotation;

        for (int i = 0; i < 3; i++)
        {
            SoldierAnimationDriver.SolveTwoBone(upper, lower, hand, position, rotation, weight);
            SwingElbow(upper, lower, hand, to, over);
            Vector3 fingers = hand.rotation * Vector3.up, forearm = hand.position - lower.position;
            float bend = Vector3.Angle(fingers, forearm);
            if (bend <= WristLimit || i == 2) break;
            Quaternion eased = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fingers, forearm), (bend - WristLimit) / bend) * rotation;
            position += rotation * LeftHold - eased * LeftHold;
            rotation = eased;
        }

        Vector3 along = (hand.position - lower.position).normalized;
        Quaternion held = hand.rotation, turned = held * Quaternion.Inverse(lower.rotation * before);
        float twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(turned.x, turned.y, turned.z), along), turned.w) * Mathf.Rad2Deg;
        lower.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, twist) * 0.5f * over, along) * lower.rotation;
        hand.rotation = held;
    }

    // After the hands are where they belong.
    public void Apply(HeldPose pose, WeaponVisuals.HandGrips g, Transform leftHand, float boltTravel, float loadTravel)
    {
        float scale = Mathf.Max(1e-4f, transform.lossyScale.x);
        boltTravel = g.boltTravel > 0f ? g.boltTravel : boltTravel;
        loadTravel = g.loadTravel > 0f ? g.loadTravel : loadTravel;

        Quaternion frame = g.Frame(transform.rotation);

        foreach (Part part in bolt)
        {
            // Handle up, then back along the barrel.
            part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
            Vector3 axis = transform.position + transform.rotation * (g.boltAxis * scale);
            Quaternion turn = frame * Quaternion.AngleAxis(BoltTurn * pose.boltLift, Vector3.forward) * Quaternion.Inverse(frame);
            part.transform.SetPositionAndRotation(
                axis + turn * (part.transform.position - axis) - frame * Vector3.forward * (boltTravel * pose.boltPull),
                turn * part.transform.rotation);
        }

        foreach (Part part in pump)
        {
            part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
            part.transform.position += g.PumpShift(pose, transform.rotation);
        }

        MoveParts(pose, g, frame, scale);

        bool carried = pose.holding && leftHand != null;
        Vector3 grip = Vector3.zero;
        Quaternion carry = Quaternion.identity;
        Vector3 load = transform.position + transform.rotation * (g.loadPoint * scale);

        if (carried)
        {
            // Turned with the hand, but lined up with the gun as it goes in.
            grip = leftHand.position + leftHand.rotation * LeftHold;
            carry = Quaternion.Slerp(leftHand.rotation * Quaternion.Inverse(transform.rotation * Quaternion.Euler(g.loadEuler)), Quaternion.identity, pose.leftToLoad);
        }

        foreach (Part part in magazine)
        {
            part.transform.SetLocalPositionAndRotation(part.position, part.rotation);

            if (carried)
            {
                // As it sits in the hand that has just pushed it home.
                Vector3 home = load + transform.rotation * (g.loadPush.normalized * loadTravel);
                part.transform.SetPositionAndRotation(grip + carry * (part.transform.position - home), carry * part.transform.rotation);
            }
            else if (g.magTurn != 0f && shots > 0)
            {
                // On by one round, right behind the shot.
                float rounds = shots - 1 + Mathf.Clamp01((Time.time - shotAt) / 0.08f);
                Quaternion spin = Quaternion.AngleAxis(g.magTurn * rounds % 360f, frame * Vector3.up);
                Vector3 axis = transform.position + transform.rotation * (g.magAxis * scale);
                part.transform.SetPositionAndRotation(axis + spin * (part.transform.position - axis), spin * part.transform.rotation);
            }
        }

        if (round != null)
        {
            if (round.activeSelf != carried)
            {
                round.SetActive(carried);
            }

            if (carried)
            {
                round.transform.SetPositionAndRotation(grip + carry * (frame * g.roundOffset), carry * frame * Quaternion.Euler(g.roundEuler));
            }
        }
    }

    private void MoveParts(HeldPose pose, WeaponVisuals.HandGrips g, Quaternion frame, float scale)
    {
        float kick = Application.isPlaying ? HeldActionRules.Kick(Time.time - shotAt) : PreviewKick;
        float back = Mathf.Max(kick, pose.open);

        for (int i = 0; i < moving.Length && i < g.moving.Length; i++)
        {
            WeaponVisuals.MovingPart how = g.moving[i];
            Vector3 pivot = transform.position + transform.rotation * (how.pivot * scale);
            Vector3 shift = Vector3.zero;
            Quaternion turn = Quaternion.identity;

            switch (how.move)
            {
                case WeaponVisuals.PartMove.Trigger: shift = frame * Vector3.back * (how.back * scale * kick); break;
                case WeaponVisuals.PartMove.Slide: shift = frame * Vector3.back * (how.back * scale * back); break;
                case WeaponVisuals.PartMove.Cover: turn = Quaternion.AngleAxis(how.degrees * HeldActionRules.Ease((pose.cant - 0.3f) / 0.7f), frame * Vector3.right); break;
                case WeaponVisuals.PartMove.Leg: turn = Quaternion.AngleAxis(how.splay * Legs, frame * Vector3.forward) * Quaternion.AngleAxis(-how.degrees * Legs, frame * Vector3.right); break;
                default: Toggle(how, g, frame, scale, back, ref pivot, out shift, out turn); break;
            }

            foreach (Part part in moving[i])
            {
                part.transform.SetLocalPositionAndRotation(part.position, part.rotation);
                part.transform.SetPositionAndRotation(pivot + turn * (part.transform.position - pivot) + shift, turn * part.transform.rotation);
            }
        }
    }

    // A pistol's toggle: fixed at the back, its knee goes up and draws the breech
    // block back along the barrel.
    private void Toggle(WeaponVisuals.MovingPart how, WeaponVisuals.HandGrips g, Quaternion frame, float scale, float back, ref Vector3 pivot, out Vector3 shift, out Quaternion turn)
    {
        Quaternion toGun = Quaternion.Inverse(g.Frame(Quaternion.identity));
        Vector3 rear = toGun * how.pivot, knee = toGun * how.knee, block = toGun * how.block;
        Vector3 raised = rear + Quaternion.AngleAxis(-how.degrees * back, Vector3.right) * (knee - rear);
        float link = Vector3.Distance(knee, block), up = raised.y - block.y;
        var drawn = new Vector3(block.x, block.y, raised.z + Mathf.Sqrt(Mathf.Max(0f, link * link - up * up)));
        shift = Vector3.zero;
        turn = Quaternion.identity;

        if (how.move == WeaponVisuals.PartMove.ToggleKnob)
        {
            turn = Quaternion.AngleAxis(-how.degrees * back, frame * Vector3.right);
        }
        else if (how.move == WeaponVisuals.PartMove.ToggleLink)
        {
            pivot = transform.position + transform.rotation * (how.knee * scale);
            turn = frame * Quaternion.FromToRotation(block - knee, drawn - raised) * Quaternion.Inverse(frame);
            shift = frame * (raised - knee) * scale;
        }
        else
        {
            shift = frame * (drawn - block) * scale;
        }
    }

    private const float BoltTurn = 65f;
    private const float WristLimit = 60f;

    // From the wrist to the middle of the closed left hand, in the hand bone's
    // frame (thumb, fingers, palm), as it holds a fore-end.
    public static readonly Vector3 LeftHold = new Vector3(0.007f, 0.043f, 0.022f);
}
