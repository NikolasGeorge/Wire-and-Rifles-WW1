using UnityEngine;

// Standing still and turning: his feet stay where they stand and come round in steps
// (TurnSteps), his hips half way with them. His back, and all he holds, looks where it did.
public partial class SoldierAnimationDriver
{
    private const float StepLift = 0.075f, StepToesDown = 16f;
    private const float StepSink = 0.02f;       // his hips, with a leg turned as far as it goes

    private readonly TurnSteps turnSteps = new TurnSteps();
    private float turnWeight;

    // For the editor's pictures: turned this far on since the last one.
    public void PreviewTurn(float yaw, float dt)
    {
        if (dt <= 0f) turnSteps.Plant(yaw);
        turnSteps.Advance(yaw, dt);
        turnWeight = 1f;
    }

    private void UpdateTurn(bool stands, float dt)
    {
        turnWeight = Mathf.MoveTowards(turnWeight, stands ? 1f : 0f, dt * 7f);
        float yaw = movementRoot.eulerAngles.y;

        if (turnWeight <= 0f)
        {
            turnSteps.Plant(yaw);
        }
        else
        {
            turnSteps.Advance(yaw, dt);
        }
    }

    // After the animation, and the crouch that is part of it; before his back is bent.
    private void TurnFeet()
    {
        if (turnWeight <= 0f || turnSteps.AtRest || movementRoot == null || spineBones == null || spineBones.Length == 0 || !animator.isHuman)
        {
            return;
        }

        FindLegs();
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);

        if (hips == null || leftThigh == null || rightThigh == null || leftSole == null || rightSole == null)
        {
            return;
        }

        float left = turnSteps.LeftOff * turnWeight, right = turnSteps.RightOff * turnWeight, body = (left + right) * 0.25f;
        Vector3 feet = movementRoot.position;
        Vector3 leftAt = FootAt(leftSole, feet, left, turnSteps.LeftUp, out Quaternion leftTurn), rightAt = FootAt(rightSole, feet, right, turnSteps.RightUp, out Quaternion rightTurn);

        Quaternion back = spineBones[0].rotation;
        hips.RotateAround(feet, Vector3.up, body);
        hips.position += Vector3.down * (StepSink * Mathf.Max(Mathf.Abs(left), Mathf.Abs(right)) / TurnSteps.Most);
        spineBones[0].rotation = back;

        leftThigh.rotation = Quaternion.AngleAxis(left - body, Vector3.up) * leftThigh.rotation;
        rightThigh.rotation = Quaternion.AngleAxis(right - body, Vector3.up) * rightThigh.rotation;
        SolveTwoBone(leftThigh, leftShin, leftSole, leftAt, leftTurn, 1f);
        SolveTwoBone(rightThigh, rightShin, rightSole, rightAt, rightTurn, 1f);
    }

    private Vector3 FootAt(Transform sole, Vector3 feet, float off, float up, out Quaternion turn)
    {
        Quaternion round = Quaternion.AngleAxis(off, Vector3.up);
        up *= turnWeight;
        turn = Quaternion.AngleAxis(StepToesDown * up, round * movementRoot.right) * round * sole.rotation;
        return feet + round * (sole.position - feet) + Vector3.up * (StepLift * up);
    }
}
