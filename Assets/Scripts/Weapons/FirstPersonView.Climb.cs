using UnityEngine;

// His own two hands on a ladder, from rung to rung like the ones others see
// (SoldierAnimationDriver.Climb.cs), and on the edge he pulls himself over; the left one on sandbags.
public partial class FirstPersonView
{
    private const float HandAcross = 0.17f;

    private void PoseClimb()
    {
        if (vaulting > 0f && carried > 0f)
        {
            Hand(arms, false, vaultHand, vaultAhead, Vector3.down, HeldActionRules.Ease(vaulting) * carried, view.transform);
        }

        float weight = HeldActionRules.Ease(climbing) * carried;

        if (weight <= 0f || controller == null)
        {
            return;
        }

        if (controller.IsOnLadder)
        {
            OnRungs(arms, controller.Ladder, transform.position, weight, view.transform);
        }
        else if (controller.IsClambering)
        {
            OnEdge(arms, controller.ClamberTo, transform, weight, view.transform);
        }
    }

    public static void OnRungs(Arms arms, LadderClimbZone ladder, Vector3 feet, float weight, Transform camera)
    {
        Vector3 at = ladder.Local(feet);
        float side = at.z > 0.1f ? -1f : 1f;
        Quaternion facing = Quaternion.LookRotation(ladder.Ahead * side, Vector3.up);

        foreach (bool right in new[] { true, false })
        {
            float along = ClimbPoseRules.LimbAt(at.y, ClimbPoseRules.HandHighest, right, ladder.Length, out float off);
            Vector3 rung = ladder.transform.TransformPoint(new Vector3((right ? HandAcross : -HandAcross) * side, along, 0f)) - facing * Vector3.forward * (0.02f + off * 0.09f);
            Hand(arms, right, rung, facing * new Vector3(0f, 0.75f, 0.65f), facing * new Vector3(0f, -0.65f, 0.75f), weight, camera);
        }
    }

    // stand: where he will stand, just past the edge.
    public static void OnEdge(Arms arms, Vector3 stand, Transform man, float weight, Transform camera)
    {
        Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(man.forward, Vector3.up), Vector3.up);

        foreach (bool right in new[] { true, false })
        {
            Vector3 hold = stand + facing * new Vector3(right ? 0.22f : -0.22f, 0.01f, -0.14f);
            Hand(arms, right, hold, facing * new Vector3(right ? -0.2f : 0.2f, 0.1f, 0.95f), Vector3.down, weight, camera);
        }
    }

    // One hand's palm on a spot, from wherever it is.
    private static void Hand(Arms arms, bool right, Vector3 spot, Vector3 fingers, Vector3 palm, float weight, Transform camera)
    {
        arms.Fold(right, false);
        Transform hand = right ? arms.rightHand : arms.leftHand;
        Quaternion turn = Quaternion.Slerp(hand.rotation, arms.HandTurn(right, fingers.normalized, palm), weight);
        Vector3 position = Vector3.Lerp(hand.position, spot - fingers.normalized * 0.075f - palm.normalized * 0.025f, weight);
        SoldierAnimationDriver.SolveTwoBone(right ? arms.rightUpper : arms.leftUpper, right ? arms.rightLower : arms.leftLower, hand, position, turn, 1f);
        arms.Fold(right, Vector3.Distance(camera.position, position) < HandClearance);
    }
}
