using UnityEngine;

// Over a row of sandbags: Jump, going at it or standing before it, takes him over with a hand on it, and
// a runner keeps most of his run (MoveRules has the numbers). Sandbags only, one high; not backwards or
// sideways, not in a charge, and not where something stands on or over them.
public partial class PlayerController
{
    // As far as his body sticks out before him (the capsule and its skin), and between two feelers.
    private const float VaultBody = 0.43f, VaultStep = 0.12f, VaultClear = 0.14f;

    private Vector3 vaultFrom, vaultAhead, vaultHand;
    private float vaultNear, vaultFar, vaultTop, vaultSpeed, vaultUntil;

    public bool IsVaulting => Time.time < vaultUntil;

    // Where his hand goes, and which way he does; false when he is not there yet, or past it.
    public bool TryGetVaultHand(out Vector3 spot, out Vector3 ahead)
    {
        spot = vaultHand;
        ahead = vaultAhead;
        float off = Vector3.Dot(vaultHand - transform.position, vaultAhead);
        return IsVaulting && off > -0.1f && off < 0.85f;
    }

    // This frame's movement over them; false = he is not at any.
    private bool Vault(bool grounded, Vector2 input, Vector3 going, float speed, out Vector3 velocity)
    {
        velocity = Vector3.zero;

        if (!IsVaulting)
        {
            bool atThem = input.y > 0.01f || input.sqrMagnitude < 0.01f;
            Vector3 ahead = input.y > 0.01f ? going.normalized : transform.forward;

            if (!grounded || isCrouching || !atThem || !GameSettings.Pressed(GameAction.Jump)
                || !TryFindSandbags(transform.position, ahead, MoveRules.VaultReach(speed), out vaultNear, out vaultFar, out vaultTop))
            {
                return false;
            }

            vaultFrom = transform.position;
            vaultAhead = ahead;
            vaultSpeed = MoveRules.VaultSpeed(speed);
            vaultHand = vaultFrom + ahead * (vaultNear + 0.08f) - Vector3.Cross(Vector3.up, ahead) * 0.27f;
            vaultHand.y = vaultTop;
            vaultUntil = Time.time + 1.2f;
        }

        // A hand on them: a shot waits as after a sprint.
        lastSprintEndTime = Time.time;
        verticalVelocity.y = 0f;
        float gone = Vector3.Dot(transform.position - vaultFrom, vaultAhead);

        // Past them: he drops down on the other side at the same speed.
        if (gone > vaultFar + VaultStep + VaultBody)
        {
            vaultUntil = 0f;
            pace = vaultAhead * vaultSpeed;
            return false;
        }

        float left = vaultTop + VaultClear - transform.position.y, dt = Mathf.Max(0.001f, Time.deltaTime);
        float along = MoveRules.VaultAlong(vaultSpeed, vaultNear - VaultStep - VaultBody - gone, left);
        velocity = vaultAhead * along + Vector3.up * Mathf.Min(MoveRules.VaultUp(left), Mathf.Max(0f, left) / dt);
        return true;
    }

    // The nearest row of sandbags he can get over: where it begins and ends that way, and its top.
    // For whoever sees him too (SoldierAnimationDriver.Climb.cs).
    public static bool TryFindSandbags(Vector3 feet, Vector3 ahead, float reach, out float near, out float far, out float top)
    {
        near = far = -1f;
        top = float.MinValue;
        ahead.y = 0f;
        ahead.Normalize();
        Vector3 across = Vector3.Cross(Vector3.up, ahead) * 0.3f;

        // Down on to them, as wide as he is.
        for (float off = 0.3f; off < reach + MoveRules.VaultThickest + 0.3f; off += VaultStep)
        {
            bool bags = false;

            for (int side = -1; side <= 1; side++)
            {
                Vector3 over = feet + ahead * off + across * side + Vector3.up * (MoveRules.VaultHighest + 0.35f);

                if (FortificationManager.FirstSolid(over, Vector3.down, MoveRules.VaultHighest + 0.35f - MoveRules.VaultLowest, out RaycastHit hit) && IsSandbags(hit.collider))
                {
                    bags = true;
                    top = Mathf.Max(top, hit.point.y);
                }
            }

            if (bags)
            {
                near = near < 0f ? off : near;
                far = off;
            }
            else if (near >= 0f || off > reach)
            {
                break;
            }
        }

        if (near < 0f || near > reach || !MoveRules.Vaults(top - feet.y, far - near))
        {
            return false;
        }

        // Room for him: over his head as he goes up, over them, and through to the other side.
        Vector3 middle = feet + ahead * ((near + far) * 0.5f);
        middle.y = top + 0.1f;
        var chest = new Vector3(feet.x, top + 0.45f, feet.z);
        float through = far + VaultBody + 0.2f;

        return !FortificationManager.FirstSolid(feet + Vector3.up, Vector3.up, top - feet.y + 0.9f, out _)
            && !FortificationManager.FirstSolid(middle, Vector3.up, 1.7f, out _)
            && !FortificationManager.FirstSolid(chest, ahead, through, out _)
            && !FortificationManager.FirstSolid(chest + Vector3.up * 0.95f, ahead, through, out _);
    }

    // Built ones, and the map's.
    private static bool IsSandbags(Collider solid)
    {
        FortificationStructure built = solid.GetComponentInParent<FortificationStructure>();
        return built != null ? built.type == FortificationType.Sandbags : solid.name.Contains("Sandbag_Wall");
    }
}
