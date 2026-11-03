using UnityEngine;

// Shared sanity checks for client-reported values. Without lag compensation
// the server cannot re-run a client's raycast exactly, so these bound what a
// report may claim instead: finite numbers, impacts close to the target the
// server actually has, and no world geometry between shooter and impact.
public static class ServerValidation
{
    // Body axis used for proximity checks, measured up from the player root
    // (the CharacterController's feet).
    private const float BodyBottomHeight = 0.2f;
    private const float BodyTopHeight = 1.8f;

    // Stops short of the impact point so the surface that was hit does not
    // count as an obstruction.
    private const float LineOfSightEndPullback = 0.3f;

    private static readonly RaycastHit[] lineOfSightHits = new RaycastHit[32];

    public static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public static bool IsFinite(Vector3 value)
    {
        return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
    }

    // Distance from a point to the vertical body axis of a player. Generous
    // enough for a downed body, which lies within ~1.8 m of its root.
    public static float DistanceToBody(Transform body, Vector3 point)
    {
        Vector3 bottom = body.position + Vector3.up * BodyBottomHeight;
        Vector3 axis = Vector3.up * (BodyTopHeight - BodyBottomHeight);
        float t = Mathf.Clamp01(Vector3.Dot(point - bottom, axis) / axis.sqrMagnitude);

        return Vector3.Distance(point, bottom + axis * t);
    }

    // True when no world geometry sits between the two points. Players and
    // practice dummies never block: they move (or differ per client) between
    // the client's raycast and this check, and the shooter's own colliders
    // sit at the origin.
    public static bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude - LineOfSightEndPullback;

        if (distance <= 0f)
        {
            return true;
        }

        int count = Physics.RaycastNonAlloc(from, delta.normalized, lineOfSightHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = lineOfSightHits[i].collider;

            if (hitCollider == null)
            {
                continue;
            }

            if (hitCollider.GetComponentInParent<PlayerNetworkHealth>() != null
                || hitCollider.GetComponentInParent<HealthComponent>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }
}
