using System.Collections.Generic;
using UnityEngine;

// A bullet that goes through cover (PierceRules): what it went in and came out at, asked
// alike by whoever fires, the server that checks him and the screens that show it.
public static class Piercing
{
    public struct Hole
    {
        public Vector3 at, normal;
        public Collider what;
    }

    private const float Past = 0.02f;
    private static readonly float[] Depths = { 0.08f, 0.2f, 0.4f, 0.65f, 0.9f };

    private static bool IsSoldier(Collider what) => what.GetComponentInParent<PlayerNetworkHealth>() != null || what.GetComponentInParent<HealthComponent>() != null
        || what.GetComponentInParent<GarrisonBody>() != null;

    // Out of the other side of what it struck, if it has the strength; what that took is
    // taken off `left`.
    public static bool Through(RaycastHit struck, Vector3 way, ref float left, out RaycastHit exit)
    {
        exit = default;

        if (left <= 0f || struck.collider == null || struck.collider is TerrainCollider || IsSoldier(struck.collider))
        {
            return false;
        }

        for (Transform part = struck.collider.transform; part != null; part = part.parent)
        {
            if (PierceRules.Stops(part.name)) return false;
        }

        // Looked back at from further and further behind it, till its far side shows.
        foreach (float depth in Depths)
        {
            float reach = Mathf.Min(depth, left) + Past;

            if (struck.collider.Raycast(new Ray(struck.point + way * reach, -way), out exit, reach))
            {
                float thick = reach - exit.distance;
                if (thick > left) return false;
                left -= Mathf.Max(thick, 0.01f);
                return true;
            }

            if (depth >= left) break;
        }

        return false;
    }

    // Everything solid between the two points, soldiers left out. False: it does not get
    // there. holes: where it went in and out (null = nobody asks).
    public static bool Reaches(Vector3 from, Vector3 to, float depth, List<Hole> holes = null)
    {
        Vector3 way = to - from;
        float distance = way.magnitude - 0.1f;
        if (distance <= 0f) return true;
        way = way.normalized;
        float done = 0f;

        // Twice the pieces: every soldier on the way is one more step.
        for (int step = 0; step < PierceRules.Pieces * 3; step++)
        {
            if (done >= distance || !Physics.Raycast(new Ray(from + way * done, way), out RaycastHit hit, distance - done, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            if (IsSoldier(hit.collider))
            {
                done += hit.distance + 0.05f;
                continue;
            }

            holes?.Add(new Hole { at = hit.point, normal = hit.normal, what = hit.collider });

            if (!Through(hit, way, ref depth, out RaycastHit exit))
            {
                return false;
            }

            holes?.Add(new Hole { at = exit.point, normal = exit.normal, what = hit.collider });
            done = Vector3.Dot(exit.point - from, way) + Past;
        }

        return false;
    }
}
