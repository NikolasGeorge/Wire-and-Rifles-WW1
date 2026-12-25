using System.Collections.Generic;
using FishNet;
using UnityEngine;

// In a match of 64 there are 118 soldiers with the bunkers' men, and most of them are behind
// whoever is playing. One he cannot see goes on living (what he does, how far he is with it),
// but his bones are not moved. Whoever needs them all the same asks for them: a photograph
// from another man's eyes (PoseFor), a body that goes limp (PoseNow).
public partial class SoldierAnimationDriver
{
    // For cameras of their own: the film's stand-ins.
    [System.NonSerialized] public bool alwaysShown;

    private static readonly List<SoldierAnimationDriver> all = new List<SoldierAnimationDriver>();
    private static readonly Vector3 Chest = new Vector3(0f, 1.1f, 0f);
    private static int lookedOn = -1;
    private static bool everyone;
    private static Vector3 eye, look;
    private static float cone;
    private bool unseen;

    // A server needs them all the same for the bunkers' shots, which strike a man as he crouches
    // or leans: every fourth frame does, 15 times a second, not all in the same one.
    private const int ServerPosesEvery = 4;

    // Out of sight only after so long: a bullet on its way to him when the shooter turned away
    // still finds him as he is.
    private const float Lingers = 1.5f;
    private float seenAt = -Lingers;
    private static int counted;
    private readonly int turn = counted++;

    private void OnEnable() => all.Add(this);

    private void OnDisable() => all.Remove(this);

    // Before this frame's animation: the first one in which he may be seen is right already.
    private void LookWhoSees()
    {
        bool needed = alwaysShown || Fallen
            || InstanceFinder.IsServerStarted && (Time.frameCount + turn) % ServerPosesEvery == 0;

        if (FrontAmbience.Headless)
        {
            SetUnseen(!needed);
            return;
        }

        if (lookedOn != Time.frameCount)
        {
            lookedOn = Time.frameCount;
            Camera his = PlayerNetworkSetup.LocalPlayerCamera;

            // The deploy map, the way down from it: everybody.
            everyone = his == null || !his.isActiveAndEnabled;

            if (!everyone)
            {
                eye = his.transform.position;
                look = his.transform.forward;
                cone = SightRules.Cone(his.fieldOfView, his.aspect);
            }
        }

        if (everyone || MaySee(eye, look, cone))
        {
            seenAt = Time.time;
        }

        SetUnseen(!needed && Time.time - seenAt >= Lingers);
    }

    private bool MaySee(Vector3 from, Vector3 way, float within)
    {
        Vector3 to = (movementRoot != null ? movementRoot : transform).position + Chest - from;
        return SightRules.MaySee(to.x, to.y, to.z, way.x, way.y, way.z, within);
    }

    private void SetUnseen(bool now)
    {
        if (unseen != now)
        {
            unseen = now;
            animator.cullingMode = now ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.AlwaysAnimate;
        }
    }

    // His bones as they are to be at this moment, if they were left alone.
    public void PoseNow()
    {
        if (!unseen || animator == null || !animator.enabled)
        {
            return;
        }

        // Unseen he stays: LateUpdate must not bend him a second time.
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Update(0f);
        PostAnimate();
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    // All that another camera has before it.
    public static void PoseFor(Camera lens)
    {
        float within = SightRules.Cone(lens.fieldOfView, lens.aspect);

        foreach (SoldierAnimationDriver soldier in all)
        {
            if (soldier.unseen && soldier.MaySee(lens.transform.position, lens.transform.forward, within))
            {
                soldier.PoseNow();
            }
        }
    }
}
