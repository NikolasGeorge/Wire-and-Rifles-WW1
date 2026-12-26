using System;

// Something on a spring: pushed, it swings out, comes back, goes a little past and settles. Worked out
// exactly, so it moves the same at any frame rate.
public struct Spring
{
    public float at, speed;

    public void Step(float dt, float frequency, float damping, float target = 0f)
    {
        float swing = frequency * (float)Math.Sqrt(1f - damping * damping), hold = damping * frequency;
        float off = at - target, fade = (float)Math.Exp(-hold * dt);
        float cos = (float)Math.Cos(swing * dt), sin = (float)Math.Sin(swing * dt);
        at = target + fade * (off * cos + (speed + hold * off) / swing * sin);
        speed = fade * (speed * cos - (hold * speed + frequency * frequency * off) / swing * sin);
    }

    // Pushed so hard that, at rest, it would swing out so far.
    public void Push(float furthest, float frequency, float damping)
    {
        double over = Math.Sqrt(1.0 - damping * damping);
        speed += furthest * frequency * (float)Math.Exp(damping * Math.Acos(damping) / over);
    }
}

// How his gun, his view and his steps move. The feel of it only: how far a gun kicks in all, where a
// shot goes, how soon he may fire and how fast he walks are not decided here. Unit-tested.
public static class FeelRules
{
    // ---- A shot ----

    // A double-barrelled gun: the button still down so long after the first shot, and the other barrel goes off too.
    // Longer than a click; till then the view is not thrown up, so that both go where he aims.
    public const float BothBarrelsAfter = 0.16f;

    // The view is thrown up over a few frames, not in one: two thirds in 20 ms, all but nothing after 60.
    public const float KickSeconds = 0.018f;

    // What of the kick still to come comes in this frame.
    public static float KickNow(float left, float dt)
    {
        return Math.Abs(left) < 0.003f ? left : left * (1f - (float)Math.Exp(-dt / KickSeconds));
    }

    // Down again: it begins gently and comes to rest gently; settle = degrees a second in between.
    public static float SettleNow(float owed, float settle, float since, float dt)
    {
        float begun = Math.Min(1f, Math.Max(0f, since) / 0.06f), near = Math.Min(1f, 0.2f + owed / 0.4f);
        return Math.Min(owed, settle * (0.25f + 0.75f * begun) * near * dt);
    }

    // The gun in his hands: there 40 ms after the shot, back with a small bounce. recovery: the gun's own
    // (WeaponRecoil), lower for a heavy one. How much of its kick is seen: less over the sights, so that
    // they stay on, and there it comes straight back more than it turns.
    public const float KickDamping = 0.6f;
    public static float KickFrequency(float recovery) => 12f + recovery;
    public static float KickMoves(float aimed) => 0.42f - 0.12f * aimed;
    public static float KickTurns(float aimed) => 0.42f - 0.2f * aimed;

    // ---- Up to the eye ----

    // A click a moment too early (the bolt not quite shut, still coming out of a run) counts when the gun is ready.
    public const float ClickKept = 0.15f;

    // How long the gun takes: as long as his aim takes to steady, so that the sights are up when it counts.
    // One with a telescope: till one sees through it.
    public const float ScopeSeconds = 0.52f, QuickestAim = 0.17f;

    public static float AimSeconds(float steadies, bool scoped)
    {
        return scoped ? ScopeSeconds : Math.Max(QuickestAim, steadies);
    }

    // 0 to 1 over that time: off at once, but not with a jerk, and to rest without creeping.
    public static float Raise(float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        float x = (float)Math.Pow(t, 0.8);
        return x * x * (3f - 2f * x);
    }

    // With a telescope the view closes in only a little till it is at his eye; then he sees through it, and
    // it comes to rest from a little wider.
    public const float ScopeLeansIn = 0.72f;
    public static float ScopeView(float aimFieldOfView, float since) => aimFieldOfView * (1f + 0.3f * (float)Math.Exp(-Math.Max(0f, since) / 0.06f));

    // The dark between the two: closing over the last of the way, open again soon after.
    public const float ScopeDarkFrom = 0.86f, ScopeDarkens = 0.07f, ScopeClears = 0.14f;

    // ---- On his feet ----

    public const float HeadFrequency = 15f, HeadDamping = 0.65f;

    // What he feels of the ground as he comes down on it (metres his head goes down); fall = metres a second,
    // a jump on the level 4.6. A kerb is nothing.
    public static float Landing(float fall) => fall < 2.5f ? 0f : Math.Min(0.15f, 0.011f * fall);
    public static float LandingNod(float fall) => fall < 2.5f ? 0f : Math.Min(3f, 0.3f * fall);
    public const float JumpDip = 0.025f;

    // Each step he takes, by how fast he goes (metres).
    public static float Footfall(float speed, bool sprinting) => sprinting ? 0.016f : 0.0022f * Math.Max(0f, Math.Min(4f, speed));
    public const float FootfallNod = 18f; // degrees a metre of it

    // He leans the way he goes sideways (degrees at a walk).
    public const float Lean = 0.8f;

    // How much of all that is left when the view is zoomed in: next to nothing through a telescope.
    public static float HeadShare(float fieldOfView, float usual)
    {
        float zoom = usual <= 0f ? 1f : Math.Max(0f, Math.Min(1f, fieldOfView / usual));
        return zoom * zoom;
    }
}
