using UnityEngine;

// Room for a body to fall in and the ground it lies on, measured in the
// world for players and garrison soldiers (which fall and which way:
// DownedPoseRules).
public static class FallPlacement
{
    private const float WallCheckHeight = 0.4f;
    private static readonly RaycastHit[] hits = new RaycastHit[16];
    private static readonly float[] clearances = new float[4];

    // Free distance from the feet along the ground, at knee height so low
    // cover and walls count but bumps in the ground do not.
    public static float Clearance(Vector3 feet, Vector3 direction, float reach)
    {
        int count = Physics.RaycastNonAlloc(feet + Vector3.up * WallCheckHeight, direction, hits, reach,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float clearance = reach;

        for (int i = 0; i < count; i++)
        {
            if (!IsBody(hits[i].collider))
            {
                clearance = Mathf.Min(clearance, hits[i].distance);
            }
        }

        return clearance;
    }

    // Clearances round a facing, in DownedPoseRules.YawCandidates order.
    // Shared array: read it before the next call.
    public static float[] Around(Vector3 feet, Vector3 forward)
    {
        for (int i = 0; i < clearances.Length; i++)
        {
            clearances[i] = Clearance(feet, Quaternion.AngleAxis(DownedPoseRules.YawCandidates[i], Vector3.up) * forward,
                DownedPoseRules.LongestFall + 0.1f);
        }

        return clearances;
    }

    public static bool TryGround(Vector3 point, out float height)
    {
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 1.2f, Vector3.down, hits, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        height = float.NegativeInfinity;

        // The highest surface under the point, ignoring anything well above
        // the feet (a table, a wall top, an overhang): a body lies on the
        // ground, not on whatever is above it.
        float highestGround = point.y + 0.7f;

        for (int i = 0; i < count; i++)
        {
            float y = hits[i].point.y;

            if (y <= highestGround && !IsBody(hits[i].collider))
            {
                height = Mathf.Max(height, y);
            }
        }

        return !float.IsNegativeInfinity(height);
    }

    // Players, garrison soldiers and practice dummies are not walls or
    // ground for a body to lie on.
    public static bool IsBody(Collider collider)
    {
        return collider == null
            || collider.GetComponentInParent<PlayerNetworkHealth>() != null
            || collider.GetComponentInParent<GarrisonBody>() != null
            || collider.GetComponentInParent<HealthComponent>() != null;
    }
}
