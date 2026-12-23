using UnityEngine;

// Climbing ladders (LadderClimbZone; the rules are in BuildRules). He takes hold
// by walking or jumping at one, forward takes him up and back takes him down
// wherever he looks, he hangs on without a key, sideways leaves it, Jump pushes
// off, and at the top forward carries him over the edge.
public partial class PlayerController
{
    [Header("Ladders")]
    [Tooltip("Metres a second up and down a ladder.")]
    public float climbSpeed = 4.8f;

    private const float FeetOffTheRungs = 0.22f;
    private const float OverTheTopSpeed = 4.8f;

    private LadderClimbZone ladder;       // the one he is on
    private LadderClimbZone passing;      // the one he goes through instead of getting caught on
    private float overTheTopUntil;
    private float noLadderUntil;
    private Vector3 ladderPush;
    private float ladderPushUntil;

    public bool IsOnLadder => ladder != null;
    public LadderClimbZone Ladder => ladder;

    // Off it: for good measure not straight back on.
    private void LeaveLadder(float seconds)
    {
        ladder = null;
        overTheTopUntil = 0f;
        noLadderUntil = Time.time + seconds;
    }

    private Vector3 LadderPush => Time.time < ladderPushUntil ? ladderPush : Vector3.zero;

    // This frame's movement on a ladder; false = he is not on one.
    private bool Climb(Vector2 input, Vector3 going, bool grounded, float speed, out Vector3 velocity)
    {
        velocity = Vector3.zero;
        Vector3 feet = transform.position;
        LadderClimbZone near = Time.time < noLadderUntil ? null : LadderClimbZone.At(feet);

        // It holds up bullets, not him: men who bump into rungs get stuck.
        LadderClimbZone beside = near != null ? near : ladder;

        if (beside != null && beside != passing)
        {
            passing = beside;

            foreach (Collider solid in beside.Solids)
            {
                if (solid != null && !solid.isTrigger)
                {
                    Physics.IgnoreCollision(characterController, solid, true);
                }
            }
        }

        if (ladder == null)
        {
            if (near == null || input.sqrMagnitude < 0.01f)
            {
                return false;
            }

            Vector3 at = near.Local(feet);
            Vector3 way = near.Ahead * (at.z < 0f ? 1f : -1f);
            bool fromBehind = at.z > 0.1f;

            // From behind only over its top, or he would be pulled through it.
            if (!BuildRules.TakesHold(Vector3.Dot(going.normalized, way), at.y, near.Length, grounded) || (fromBehind && at.y < 0.6f))
            {
                return false;
            }

            ladder = near;
            overTheTopUntil = 0f;
        }

        if (!ladder.isActiveAndEnabled || !ladder.Usable)
        {
            LeaveLadder(0f);
            return false;
        }

        Vector3 ahead = ladder.Ahead;
        Vector3 on = ladder.Local(feet);

        if (GameSettings.Pressed(GameAction.Jump))
        {
            LeaveLadder(0.5f);
            ladderPush = -ahead * 2.6f;
            ladderPushUntil = Time.time + 0.4f;
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity) * 0.6f;
            return false;
        }

        float climb = BuildRules.Climb(input.y, Vector3.Dot(transform.forward, ahead), climbSpeed);

        // Over the edge, once there is ground to stand on in front of his feet.
        if (climb > 0f && overTheTopUntil <= 0f && LedgeAhead(feet, ahead, ladder.transform.position.y + 0.4f))
        {
            overTheTopUntil = Time.time + 0.9f;
        }

        if (overTheTopUntil > 0f)
        {
            if (Time.time > overTheTopUntil || climb < 0f || (on.z > 0.35f && grounded))
            {
                LeaveLadder(0.4f);
                verticalVelocity.y = 0f;
                return false;
            }

            velocity = ahead * OverTheTopSpeed + Vector3.up * (on.z < 0.25f ? 3.2f : -3f);
            verticalVelocity.y = 0f;
            return true;
        }

        // Nothing up there: he stays with his feet near the last rungs.
        if (climb > 0f && on.y > ladder.Length - 0.5f)
        {
            climb = 0f;
        }

        if (climb < 0f && grounded && on.y < 0.5f)
        {
            LeaveLadder(0.3f);
            return false;
        }

        // Sideways, and out of reach of it.
        if (LadderClimbZone.At(feet) != ladder)
        {
            LeaveLadder(0.2f);
            return false;
        }

        float aside = Vector3.Dot(going, ladder.transform.right);
        float across = Mathf.Abs(input.x) > 0.1f && Mathf.Abs(aside) > 0.3f ? aside * speed * 0.6f : Mathf.Clamp(-on.x * 5f, -1f, 1f);
        velocity = ladder.transform.up * climb
            + ladder.transform.right * across
            + ahead * Mathf.Clamp((-FeetOffTheRungs - on.z) * 8f, -2f, 2f);
        verticalVelocity.y = 0f;
        return true;
    }

    // Level ground close in front of his feet and about as high as they are.
    private static bool LedgeAhead(Vector3 feet, Vector3 ahead, float above)
    {
        return FortificationManager.FirstSolid(feet + ahead * 0.8f + Vector3.up * 1.1f, Vector3.down, 1.35f, out RaycastHit ground)
            && ground.normal.y > 0.75f && ground.point.y < feet.y + 0.25f && ground.point.y > above;
    }
}
