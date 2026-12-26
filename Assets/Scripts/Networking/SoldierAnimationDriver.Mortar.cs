using System.Collections.Generic;
using UnityEngine;

// The man at the trench mortar as others see him, and his own arms and knees as he sees them:
// crouched behind it, both hands at it, the right one fetches the next bomb (MortarGun has where).
public partial class SoldierAnimationDriver
{
    private MortarGun serves;

    private HeldAction Task => previewAction != HeldAction.None ? previewAction : Application.isPlaying ? action : HeldAction.None;

    // True = his hands are seen to.
    private bool HoldMortar(HeldPose pose)
    {
        bool at = Task == HeldAction.Mortar && pose.reach > 0f;
        Prop held = heldSlot >= 1 && heldSlot <= SoldierPoseRules.MaxSlot ? props[heldSlot] : null;

        // It stands before him: not in his hand as well.
        if (at || serves != null)
        {
            if (held != null && held.instance != null && held.instance.activeSelf == at)
            {
                held.instance.SetActive(!at);
            }
        }

        if (!at)
        {
            serves = null;
            return false;
        }

        Transform root = movementRoot != null ? movementRoot : transform;
        if (serves == null) serves = MortarGun.Near(root.position);
        if (serves != null) serves.MannedAt = Time.time;

        if (serves == null || leftUpperArm == null || leftForearm == null || leftHand == null || rightUpperArm == null || rightForearm == null || rightHand == null)
        {
            return true;
        }

        serves.Hands(out Vector3 left, out Vector3 right, out bool lifts);
        Quaternion leftTurn = root.rotation * GunParts.LeftHandTurn(new Vector3(0.45f, -0.45f, 0.77f), new Vector3(0.5f, -0.85f, 0f));
        GunParts.ReachLeft(leftUpperArm, leftForearm, leftHand, left - leftTurn * GunParts.LeftHold, leftTurn, pose.reach, pose.reach);
        Quaternion rightTurn = root.rotation * GunParts.LeftHandTurn(lifts ? new Vector3(-0.6f, -0.1f, 0.8f) : new Vector3(-0.3f, -0.55f, 0.78f), lifts ? new Vector3(-0.8f, 0f, -0.6f) : Vector3.down);
        SolveTwoBone(rightUpperArm, rightForearm, rightHand, right - rightTurn * RightHold, rightTurn, pose.reach);
        return true;
    }

    // Everybody out of a picture that is taken from above (MortarCrew's map: it must not show him
    // where anyone is).
    private static readonly List<Renderer> parts = new List<Renderer>(), taken = new List<Renderer>();

    public static void HideAll(bool hide)
    {
        if (!hide)
        {
            foreach (Renderer part in taken)
            {
                if (part != null) part.forceRenderingOff = false;
            }

            taken.Clear();
            return;
        }

        foreach (SoldierAnimationDriver man in all)
        {
            man.GetComponentsInChildren(parts);

            foreach (Renderer part in parts)
            {
                if (!part.forceRenderingOff)
                {
                    part.forceRenderingOff = true;
                    taken.Add(part);
                }
            }
        }
    }
}
