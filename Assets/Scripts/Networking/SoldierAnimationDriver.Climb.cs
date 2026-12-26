using UnityEngine;

// A man on a ladder as others see him: his body to it and leaning with it, hands and
// feet from rung to rung (ClimbPoseRules), his gun on his back. The moment he stops,
// aims or shoots he has it in his hands again, as he has in his own view. And in the
// air: his legs drawn up, his left hand on the edge he pulls himself over.
public partial class SoldierAnimationDriver
{
    private const float ClimbLean = 13f;            // degrees, less than the ladder
    private const float ClimbAcross = 0.17f;        // a hand or foot from the ladder's middle
    private const float HandsFreeSeconds = 0.45f;   // after he last went up or down

    private static readonly RaycastHit[] under = new RaycastHit[8];
    private LadderClimbZone climbed;
    private float climbWeight;
    private Vector3 climbLast;
    private float climbMovedAt = -9f, climbShotAt = -9f;
    private bool handsOnRungs;

    private float airWeight, edgeWeight, airSince = -1f, lookForEdgeAt;
    private Vector3 edge;
    private bool atEdge;
    private Transform leftThigh, leftShin, leftSole, rightThigh, rightShin, rightSole;

    // For the editor's pictures.
    public void PreviewClimb(LadderClimbZone ladder)
    {
        climbed = ladder;
        climbWeight = ladder != null ? 1f : 0f;
        HandsOnRungs(ladder != null);
    }

    public void PreviewAir(float air, Vector3? hold)
    {
        airWeight = air;
        edgeWeight = hold.HasValue ? 1f : 0f;
        edge = hold ?? Vector3.zero;
    }

    private void UpdateAir(Vector3 feet, float rise, float dt)
    {
        // Only who goes up or down is asked for, and not for every step in the ground.
        bool air = climbed == null && (Mathf.Abs(rise) > 0.8f || airWeight > 0.3f) && !StandsOnSomething(feet);
        airSince = !air ? -1f : airSince < 0f ? Time.time : airSince;
        bool off = air && Time.time - airSince > 0.06f;
        airWeight = Mathf.MoveTowards(airWeight, off ? 1f : 0f, dt * (off ? 6f : 9f));

        if (rise > 1.5f && !atEdge && Time.time >= lookForEdgeAt)
        {
            lookForEdgeAt = Time.time + 0.08f;
            Vector3 ahead = Vector3.ProjectOnPlane(movementRoot.forward, Vector3.up).normalized;
            atEdge = PlayerController.TryFindEdge(feet, ahead, out Vector3 stand);
            edge = atEdge ? stand - ahead * 0.16f : edge;

            // Over a row of sandbags: a hand on them.
            if (!atEdge && PlayerController.TryFindSandbags(feet, ahead, 1.1f, out float near, out _, out float top))
            {
                atEdge = true;
                edge = feet + ahead * (near + 0.06f);
                edge.y = top;
            }
        }

        if (atEdge && (feet.y > edge.y - 0.35f || rise < 0.3f || action == HeldAction.Reload))
        {
            atEdge = false;
        }

        edgeWeight = Mathf.MoveTowards(edgeWeight, atEdge ? 1f : 0f, dt * (atEdge ? 9f : 7f));
    }

    // Down again: his knees give for a moment, as if to crouch.
    private const float LandSeconds = 0.36f, LandDeep = 0.42f;
    private bool wasInTheAir;
    private float landedAt = -9f, landing;

    // How far down his body is, crouched or landing.
    private float Low => Mathf.Max(CrouchWeight, landing);

    private void UpdateLanding()
    {
        if (airWeight > 0.7f)
        {
            wasInTheAir = true;
        }
        else if (wasInTheAir && airWeight < 0.5f)
        {
            wasInTheAir = false;
            landedAt = climbed == null ? Time.time : -9f;
        }

        float t = (Time.time - landedAt) / LandSeconds;
        landing = t < 1f ? Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)) * LandDeep : 0f;
    }

    private void UpdateClimb(Vector3 feet, float dt)
    {
        // Men who stand still (the garrison) need no looking for ladders.
        bool still = climbed == null && (feet - climbLast).sqrMagnitude < 1e-7f;
        LadderClimbZone near = still ? null : LadderClimbZone.At(feet);

        float rise = dt > 0f ? (feet.y - climbLast.y) / dt : 0f;
        climbLast = feet;

        if (Mathf.Abs(rise) > 0.4f)
        {
            climbMovedAt = Time.time;
        }

        if (near != null)
        {
            climbed = near;
        }

        bool on = near != null && !Aiming && Time.time - climbMovedAt < HandsFreeSeconds && Time.time - climbShotAt > 1f
            && action != HeldAction.Reload && !HeldActionRules.IsHands(action) && action != HeldAction.Swing && !throwHeld
            && near.Local(feet).y > 0.15f && !StandsOnSomething(feet);

        climbWeight = Mathf.MoveTowards(climbWeight, on ? 1f : 0f, dt * (on ? 7f : 5f));
        HandsOnRungs(on);

        if (climbWeight <= 0f)
        {
            climbed = null;
        }

        if (poseSource == null)
        {
            UpdateAir(feet, Mathf.Abs(rise) > 40f ? 0f : rise, dt);
        }
    }

    private static bool StandsOnSomething(Vector3 feet)
    {
        int count = Physics.RaycastNonAlloc(feet + Vector3.up * 0.15f, Vector3.down, under, 0.4f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider solid = under[i].collider;

            if (solid.GetComponentInParent<LadderClimbZone>() == null && solid.GetComponentInParent<PlayerNetworkSetup>() == null)
            {
                return true;
            }
        }

        return false;
    }

    private void HandsOnRungs(bool on)
    {
        if (handsOnRungs != on)
        {
            handsOnRungs = on;
            PlaceProps();

            if (!on && Application.isPlaying && action == HeldAction.None)
            {
                StartAction(HeldAction.Draw, HeldActionRules.DrawSeconds);
            }
        }
    }

    // Before the spine is bent: turned to the ladder, and leaning with it.
    private void ClimbBody()
    {
        Transform hips = climbWeight > 0f && climbed != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;

        if (hips == null || movementRoot == null)
        {
            return;
        }

        Vector3 feet = movementRoot.position, ahead = climbed.Ahead;

        if (climbed.Local(feet).z > 0.1f)
        {
            ahead = -ahead;
        }

        float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(movementRoot.forward, Vector3.up), ahead, Vector3.up);
        hips.RotateAround(feet, Vector3.up, turn * climbWeight);
        hips.RotateAround(feet, Vector3.Cross(Vector3.up, ahead), ClimbLean * climbWeight);

        // His head still where he looks, as far as it goes.
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        head.rotation = Quaternion.AngleAxis(Mathf.Clamp(-turn, -65f, 65f) * climbWeight, Vector3.up) * head.rotation;
    }

    // Last: hands and feet to the rungs.
    private void ClimbLimbs()
    {
        bool climbs = climbWeight > 0f && climbed != null;

        if (!climbs && airWeight <= 0f && edgeWeight <= 0f || movementRoot == null || !animator.isHuman || leftUpperArm == null || rightUpperArm == null)
        {
            return;
        }

        FindLegs();

        if (!climbs)
        {
            InTheAir();
            return;
        }

        Vector3 at = climbed.Local(movementRoot.position);
        float side = at.z > 0.1f ? -1f : 1f;    // from behind it, everything the other way round
        Quaternion facing = Quaternion.LookRotation(climbed.Ahead * side, Vector3.up);
        Quaternion fist = facing * GunParts.LeftHandTurn(new Vector3(0f, 0.75f, 0.65f), new Vector3(0f, -0.65f, 0.75f));

        Vector3 On(float highest, bool second, float across, float away)
        {
            float along = ClimbPoseRules.LimbAt(at.y, highest, second, climbed.Length, out float off);
            return climbed.transform.TransformPoint(new Vector3(across * side, along, 0f)) - facing * Vector3.forward * (away + off * 0.09f);
        }

        Vector3 left = On(ClimbPoseRules.HandHighest, false, -ClimbAcross, 0.02f), right = On(ClimbPoseRules.HandHighest, true, ClimbAcross, 0.02f);
        SolveTwoBone(leftUpperArm, leftForearm, leftHand, left - fist * GunParts.LeftHold, fist, climbWeight);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, right - fist * RightHold, fist, climbWeight);

        // The ball of the foot on the rung, the ankle over and behind it.
        Vector3 ankle = Vector3.up * 0.13f;
        SolveTwoBone(rightThigh, rightShin, rightSole, On(ClimbPoseRules.FootHighest, false, ClimbAcross * 0.8f, 0.13f) + ankle, rightSole.rotation, climbWeight);
        SolveTwoBone(leftThigh, leftShin, leftSole, On(ClimbPoseRules.FootHighest, true, -ClimbAcross * 0.8f, 0.13f) + ankle, leftSole.rotation, climbWeight);
    }

    private void FindLegs()
    {
        if (leftThigh == null)
        {
            leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftShin = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftSole = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightShin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightSole = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        }
    }

    private void InTheAir()
    {
        Vector3 right = movementRoot.right;

        void Bend(Transform bone, float degrees) => bone.rotation = Quaternion.AngleAxis(degrees * airWeight, right) * bone.rotation;

        Bend(leftThigh, -40f);
        Bend(leftShin, 62f);
        Bend(rightThigh, -10f);
        Bend(rightShin, 46f);

        if (edgeWeight > 0f)
        {
            // Flat on the edge, fingers ahead; his gun in the other hand.
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(movementRoot.forward, Vector3.up), Vector3.up);
            Quaternion flat = facing * GunParts.LeftHandTurn(new Vector3(0.25f, 0.1f, 0.95f), Vector3.down);
            Vector3 hold = edge + facing * new Vector3(-0.24f, 0.02f, 0f);
            GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, hold - flat * GunParts.LeftHold, flat, edgeWeight, edgeWeight);
        }
    }
}
