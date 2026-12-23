using UnityEngine;

// Out of a trench without a ladder: Jump, with the edge of the ground (or of a
// trench wall) in front of him at chest height, pulls him up over it. Up to
// BuildRules.ClamberHighest: out of any hole in the open, and off a fire step
// over the wall, but not straight up from the floor of a deep trench. Never on
// to houses, sandbags or through wire.
public partial class PlayerController
{
    [Header("Clambering")]
    [Tooltip("Metres a second up over an edge.")]
    public float clamberSpeed = 4.6f;

    private const float ClamberReach = 1.1f;

    private Vector3 clamberTo;
    private float clamberUntil;

    public bool IsClambering => Time.time < clamberUntil;
    public Vector3 ClamberTo => clamberTo;

    // This frame's movement over an edge; false = he is not at one.
    private bool Clamber(bool grounded, out Vector3 velocity)
    {
        velocity = Vector3.zero;

        if (!IsClambering)
        {
            if (!grounded || isCrouching || !GameSettings.Pressed(GameAction.Jump) || !TryFindEdge(out clamberTo))
            {
                return false;
            }

            float height = clamberTo.y - transform.position.y;
            clamberUntil = Time.time + height / clamberSpeed + 0.8f;
        }

        // Both hands on the edge: a shot waits as after a sprint.
        lastSprintEndTime = Time.time;
        verticalVelocity.y = 0f;
        Vector3 left = clamberTo - transform.position;
        Vector3 along = new Vector3(left.x, 0f, left.z);

        if (left.y > -0.05f)
        {
            // Never past it in one long frame.
            velocity = Vector3.up * Mathf.Min(clamberSpeed, (left.y + 0.1f) / Mathf.Max(0.001f, Time.deltaTime));
            return true;
        }

        if (along.magnitude < 0.12f || Vector3.Dot(along, transform.forward) < -0.3f)
        {
            clamberUntil = 0f;
            return false;
        }

        velocity = along.normalized * Mathf.Min(clamberSpeed, along.magnitude / Mathf.Max(0.001f, Time.deltaTime));
        return true;
    }

    // The nearest level place in front of him that is too high to jump on to.
    private bool TryFindEdge(out Vector3 edge) => TryFindEdge(transform.position, transform.forward, out edge);

    // For whoever sees him too (SoldierAnimationDriver.Climb.cs).
    public static bool TryFindEdge(Vector3 feet, Vector3 ahead, out Vector3 edge)
    {
        ahead.y = 0f;
        ahead.Normalize();
        edge = feet;

        for (float off = 0.45f; off <= ClamberReach; off += 0.13f)
        {
            Vector3 over = feet + ahead * off + Vector3.up * (BuildRules.ClamberHighest + 0.35f);

            if (!FortificationManager.FirstSolid(over, Vector3.down, BuildRules.ClamberHighest + 0.3f, out RaycastHit top)
                || !BuildRules.Clambers(top.point.y - feet.y) || top.normal.y < 0.7f || !IsTrenchEdge(top.collider))
            {
                continue;
            }

            // The bags stand back a little from the boards of a wall: up on to those, not
            // on the ledge before them.
            for (float further = 0.12f; further < 0.4f; further += 0.12f)
            {
                if (FortificationManager.FirstSolid(over + ahead * further, Vector3.down, BuildRules.ClamberHighest + 0.3f, out RaycastHit higher)
                    && higher.point.y > top.point.y + 0.01f && higher.collider.transform == top.collider.transform)
                {
                    top = higher;
                }
            }

            if (!BuildRules.Clambers(top.point.y - feet.y))
            {
                return false;
            }

            // Not in under a roof, nor through what stands on the edge.
            Vector3 stand = top.point + ahead * 0.2f;

            if (FortificationManager.FirstSolid(top.point + Vector3.up * 0.1f, Vector3.up, 1.7f, out _)
                || FortificationManager.FirstSolid(new Vector3(feet.x, top.point.y + 0.5f, feet.z), ahead, Vector3.Dot(top.point - feet, ahead) + 0.5f, out _)
                || FortificationManager.FirstSolid(feet + Vector3.up, Vector3.up, top.point.y - feet.y + 0.9f, out _))
            {
                return false;
            }

            edge = new Vector3(stand.x, top.point.y, stand.z);
            return true;
        }

        return false;
    }

    // The ground, a trench wall that was built, or one of the map's.
    private static bool IsTrenchEdge(Collider solid)
    {
        FortificationStructure built = solid.GetComponentInParent<FortificationStructure>();
        return solid is TerrainCollider || (built != null ? FortificationManager.IsTrenchWall(built.type) : solid.name.StartsWith("Trench_"));
    }
}
