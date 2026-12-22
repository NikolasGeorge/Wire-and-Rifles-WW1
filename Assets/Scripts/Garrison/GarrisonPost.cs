using UnityEngine;

// One garrison soldier's place at a bunker window, made by the map builder
// (Tools > Wire and Warfare > Build Western Front Map) under
// "Garrison (generated)". The transform is his feet, facing out of the
// window; GarrisonManager mans it and runs him.
public class GarrisonPost : MonoBehaviour
{
    public Team team = Team.AlliedPowers;
    public GarrisonRole role = GarrisonRole.Rifleman;

    [Tooltip("Eye height above the feet: where he looks and shoots from (the window's open height).")]
    public float eyeHeight = 1.55f;

    [Tooltip("Crouched at a low window.")]
    public bool crouch;

    [Tooltip("How far he can turn to the left / right of his facing and still see out (degrees).")]
    public float arcLeft = 30f;
    public float arcRight = 30f;

    [Tooltip("The window's opening above his feet (bottom / top, metres), measured by the map builder. 0/0 = unknown: eyeHeight and crouch are used as set.")]
    public float windowLow;
    public float windowHigh;

    public Vector3 Eye => transform.position + Vector3.up * eyeHeight;

    // Stand or crouch the way a player would at this window, with the
    // player's own eye heights (GarrisonRules.ChooseCrouch). Server and
    // clients both run it from the same data, so they agree.
    public void ApplyStance(float standEye, float crouchEye)
    {
        if (windowHigh <= windowLow)
        {
            return;
        }

        crouch = GarrisonRules.ChooseCrouch(windowLow, windowHigh, standEye, crouchEye);
        eyeHeight = GarrisonRules.EyeAt(crouch, standEye, crouchEye, windowLow, windowHigh);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = team == Team.CentralPowers ? new Color(0.9f, 0.3f, 0.2f) : new Color(0.3f, 0.5f, 0.95f);
        Vector3 feet = transform.position;
        Gizmos.DrawWireSphere(feet + Vector3.up * 0.3f, 0.3f);
        Gizmos.DrawLine(feet, Eye);
        Gizmos.DrawWireSphere(Eye, role == GarrisonRole.Lmg ? 0.22f : 0.14f);

        float reach = 6f;
        Vector3 left = Quaternion.Euler(0f, -arcLeft, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, arcRight, 0f) * transform.forward;
        Gizmos.DrawLine(Eye, Eye + left * reach);
        Gizmos.DrawLine(Eye, Eye + right * reach);
        Gizmos.DrawLine(Eye, Eye + transform.forward * reach * 1.3f);
    }
}
