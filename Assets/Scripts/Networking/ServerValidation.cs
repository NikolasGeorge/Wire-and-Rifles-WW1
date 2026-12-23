using FishNet.Connection;
using FishNet.Object;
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
        Vector3 feet = body.position;

        return PositionHistory.DistanceToBodyAxis(feet.x, feet.y, feet.z, point.x, point.y, point.z,
            BodyBottomHeight, BodyTopHeight);
    }

    // Interpolation delay on the way to the shooter's screen, in ticks: the
    // player NetworkTransform interpolates 2 ticks, counted on the server and
    // on the shooter's client.
    private const int InterpolationTicks = 4;
    private const double LookBackSlackSeconds = 0.1;
    private const double MaxLookBackSeconds = 1.0;

    // Clients report their own ping (for the scoreboard), so a cheat could
    // claim a huge one to search further back in time. Pings past this are
    // treated as this; a real player that laggy has bigger problems.
    private const int MaxTrustedPingMs = 400;

    // Distance from a point to where the target's body was at any time the
    // shooter could have been seeing it: the last (round trip +
    // interpolation + slack) seconds. PositiveInfinity for targets the server
    // keeps no history for (practice dummies).
    public static float DistanceToRecentBody(NetworkObject target, Vector3 point, NetworkConnection shooter,
        out double lookBackSeconds)
    {
        lookBackSeconds = 0.0;

        PlayerController controller = target != null ? target.GetComponent<PlayerController>() : null;

        if (controller == null || controller.ServerHistory == null || controller.ServerHistory.Count == 0)
        {
            return float.PositiveInfinity;
        }

        int ping = shooter != null && TeamTicketManager.Instance != null
            ? TeamTicketManager.Instance.ServerGetPing(shooter.ClientId)
            : 0;

        // Unknown (0) also gets the cap rather than the full look-back.
        ping = ping <= 0 ? MaxTrustedPingMs : System.Math.Min(ping, MaxTrustedPingMs);

        double tickDelta = controller.TimeManager != null ? controller.TimeManager.TickDelta : 1.0 / 30.0;
        lookBackSeconds = PositionHistory.LookBackSeconds(ping, InterpolationTicks * tickDelta, LookBackSlackSeconds,
            MaxLookBackSeconds);

        double now = Time.timeAsDouble;

        return controller.ServerHistory.MinDistanceToBody(now - lookBackSeconds, now, point.x, point.y, point.z,
            BodyBottomHeight, BodyTopHeight);
    }

    // What a sphere cast struck, with nothing solid between it and the eye.
    public static bool CanTouch(Vector3 eye, RaycastHit hit)
    {
        // Touching it from the start, a cast has no point to give.
        return HasLineOfSight(eye, hit.distance > 0f ? hit.point : hit.collider.bounds.center);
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
                || hitCollider.GetComponentInParent<HealthComponent>() != null
                || hitCollider.GetComponentInParent<GarrisonBody>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }
}
