using System;

// What a soldier's hands do besides holding still: working the bolt,
// reloading, bringing an item up, winding up and throwing a grenade, swinging
// a tool. Pure timing and shape, shared by the first-person view
// (FirstPersonView) and the soldier other players see
// (SoldierAnimationDriver), so both show the same motion at the same moments.
// Unit-tested in Tests/.
//
// A HeldPose moves the held thing in its own frame (x right, y up, z along
// the barrel or towards where the item points), turning about the right
// hand's grip: metres and degrees. pitch + = muzzle up, yaw + = muzzle right,
// roll + = top to the right.
public enum HeldAction : byte
{
    None,
    Bolt,
    Reload,
    Draw,
    Swing,
    Throw
}

public struct HeldPose
{
    public float x, y, z;
    public float pitch, yaw, roll;

    public float rightToBolt; // 0 = right hand on the grip, 1 = on the bolt handle
    public float boltLift;    // 0..1 handle turned up
    public float boltPull;    // 0..1 bolt drawn back
    public float leftToLoad;  // 0 = left hand where it rests, 1 = at the loading point
    public float loadPush;    // 0..1 pressing rounds in
    public bool released;     // a throw has let go of the item

    public static HeldPose Lerp(HeldPose a, HeldPose b, float t)
    {
        return new HeldPose
        {
            x = a.x + (b.x - a.x) * t,
            y = a.y + (b.y - a.y) * t,
            z = a.z + (b.z - a.z) * t,
            pitch = a.pitch + (b.pitch - a.pitch) * t,
            yaw = a.yaw + (b.yaw - a.yaw) * t,
            roll = a.roll + (b.roll - a.roll) * t,
            rightToBolt = a.rightToBolt + (b.rightToBolt - a.rightToBolt) * t,
            boltLift = a.boltLift + (b.boltLift - a.boltLift) * t,
            boltPull = a.boltPull + (b.boltPull - a.boltPull) * t,
            leftToLoad = a.leftToLoad + (b.leftToLoad - a.leftToLoad) * t,
            loadPush = a.loadPush + (b.loadPush - a.loadPush) * t,
            released = t < 0.5f ? a.released : b.released
        };
    }

    public static HeldPose Scaled(HeldPose a, float k)
    {
        a.x *= k;
        a.y *= k;
        a.z *= k;
        a.pitch *= k;
        a.yaw *= k;
        a.roll *= k;
        return a;
    }

    public bool IsRest => x == 0f && y == 0f && z == 0f && pitch == 0f && yaw == 0f && roll == 0f
        && rightToBolt == 0f && leftToLoad == 0f && !released;
}

public static class HeldActionRules
{
    // Same as PlayerItemSlots.switchTime: the item is up when it can be used.
    public const float DrawSeconds = 0.35f;

    // A tool strikes this long after the click: the damage, the dig and both
    // animations go by it, so whoever is swung at sees all of the wind-up.
    public const float SwingHitSeconds = 0.45f;
    private const float SwingStrike = 0.5f;
    public const float SwingSeconds = SwingHitSeconds / SwingStrike;

    // The clip others see (SoldierAnimationDriver; the throw clip at 1.4 x):
    // the hand strikes at 0.475 of it. Started this far in, that is on time.
    public const float SwingClipSeconds = 2.333f / 1.4f;
    public const float SwingClipStart = 0.475f - SwingHitSeconds / SwingClipSeconds;

    public const float ThrowSeconds = 0.55f;

    // Share of the throw at which the grenade leaves the hand.
    public const float ThrowRelease = 0.28f;

    // The bolt is worked this long after the shot (the recoil settles first).
    public const float BoltDelay = 0.1f;

    // Wind-up while a grenade is cooked (held at full weight).
    public static readonly HeldPose Cook = new HeldPose { x = 0.07f, y = 0.13f, z = -0.2f, pitch = -28f, roll = 12f };

    // Lowered, out of the way: where a drawn item comes up from.
    public static readonly HeldPose Lowered = new HeldPose { x = 0.05f, y = -0.24f, z = -0.1f, pitch = -42f, roll = 18f };

    public static float BoltSeconds(float cycleTime)
    {
        return Clamp(cycleTime - BoltDelay - 0.15f, 0.4f, 0.9f);
    }

    // Shell-by-shell reloads take reloadTime per shell.
    public static float ReloadSeconds(float reloadTime, int shells, bool shellByShell)
    {
        return shellByShell ? Math.Max(0.05f, reloadTime) * Math.Max(1, shells) : Math.Max(0.05f, reloadTime);
    }

    // How many pushes the left hand makes while reloading: one per shell,
    // a stripper clip or magazine is one.
    public static int ReloadStrokes(int shells, bool shellByShell)
    {
        return shellByShell ? Math.Max(1, shells) : 1;
    }

    // t = share of the action done (0..1). Rest before 0 and after 1, except
    // Draw (lowered before 0) and Throw (wound up before 0, lowered after).
    public static HeldPose Evaluate(HeldAction action, float t, int strokes = 1, bool boltAction = false)
    {
        switch (action)
        {
            case HeldAction.Bolt: return Bolt(Clamp01(t));
            case HeldAction.Reload: return Reload(Clamp01(t), Math.Max(1, strokes), boltAction);
            case HeldAction.Draw: return Draw(Clamp01(t));
            case HeldAction.Swing: return Swing(Clamp01(t));
            case HeldAction.Throw: return Throw(Clamp01(t));
            default: return default;
        }
    }

    private static HeldPose Bolt(float t)
    {
        float cant = Window(t, 0f, 0.2f, 0.8f, 1f);
        return new HeldPose
        {
            x = -0.02f * cant,
            y = 0.012f * cant,
            pitch = 4f * cant,
            roll = -14f * cant,
            rightToBolt = Window(t, 0f, 0.22f, 0.8f, 1f),
            boltLift = Window(t, 0.22f, 0.32f, 0.68f, 0.78f),
            boltPull = Window(t, 0.32f, 0.46f, 0.54f, 0.68f)
        };
    }

    private static HeldPose Reload(float t, int strokes, bool boltAction)
    {
        float tilt = Window(t, 0f, 0.15f, 0.85f, 1f);
        var pose = new HeldPose
        {
            x = -0.05f * tilt,
            y = -0.035f * tilt,
            z = -0.03f * tilt,
            pitch = 12f * tilt,
            roll = -24f * tilt,
            leftToLoad = Window(t, 0.1f, 0.24f, 0.76f, 0.9f)
        };

        // One push per stroke between the hand arriving and leaving.
        if (t > 0.24f && t < 0.76f)
        {
            float phase = (t - 0.24f) / 0.52f * strokes;
            pose.loadPush = 0.5f - 0.5f * (float)Math.Cos(2.0 * Math.PI * (phase - Math.Floor(phase)));
        }

        // Bolt actions: open the bolt first, close it at the end.
        if (boltAction)
        {
            pose.rightToBolt = Window(t, 0.02f, 0.1f, 0.2f, 0.28f) + Window(t, 0.74f, 0.82f, 0.92f, 1f);
            pose.boltLift = Window(t, 0.1f, 0.13f, 0.87f, 0.9f);
            pose.boltPull = Window(t, 0.13f, 0.19f, 0.81f, 0.87f);
        }

        return pose;
    }

    private static HeldPose Draw(float t)
    {
        return HeldPose.Lerp(Lowered, default, EaseOut(t));
    }

    private static HeldPose Swing(float t)
    {
        var raised = new HeldPose { x = 0.04f, y = 0.1f, z = -0.07f, pitch = -38f, roll = 12f };
        var struck = new HeldPose { x = -0.13f, y = -0.11f, z = 0.18f, pitch = 58f, roll = -12f };

        if (t < 0.36f)
        {
            return HeldPose.Lerp(default, raised, Ease(t / 0.36f));
        }

        if (t < SwingStrike)
        {
            return HeldPose.Lerp(raised, struck, Ease((t - 0.36f) / (SwingStrike - 0.36f)));
        }

        return HeldPose.Lerp(struck, default, Ease((t - SwingStrike) / (1f - SwingStrike)));
    }

    private static HeldPose Throw(float t)
    {
        var release = new HeldPose { x = -0.1f, y = 0.09f, z = 0.3f, pitch = 32f, roll = -6f, released = true };
        var follow = new HeldPose { x = -0.16f, y = -0.26f, z = 0.08f, pitch = 62f, roll = -10f, released = true };
        HeldPose lowered = Lowered;
        lowered.released = true;

        HeldPose cook = Cook;

        if (t < ThrowRelease)
        {
            HeldPose pose = HeldPose.Lerp(cook, release, Ease(t / ThrowRelease));
            pose.released = false;
            return pose;
        }

        if (t < 0.6f)
        {
            return HeldPose.Lerp(release, follow, Ease((t - ThrowRelease) / (0.6f - ThrowRelease)));
        }

        return HeldPose.Lerp(follow, lowered, Ease((t - 0.6f) / 0.4f));
    }

    // Up from a to b, held, down from c to d (eased).
    public static float Window(float t, float a, float b, float c, float d)
    {
        if (t <= a || t >= d)
        {
            return 0f;
        }

        if (t < b)
        {
            return Ease((t - a) / (b - a));
        }

        if (t <= c)
        {
            return 1f;
        }

        return 1f - Ease((t - c) / (d - c));
    }

    public static float Ease(float t)
    {
        t = Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    public static float EaseOut(float t)
    {
        t = Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    private static float Clamp01(float t) => t < 0f ? 0f : t > 1f ? 1f : float.IsNaN(t) ? 0f : t;

    private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
}
