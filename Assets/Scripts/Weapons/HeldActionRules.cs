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
    Throw,
    Mask,        // the gas mask on, off
    Unmask,
    Bandage,     // his own arm, a teammate
    BandageMate,
    Revive,
    Pump,        // a pump shotgun, after every shot
    Build,       // at work on something that is being built, for as long as it takes
    Inject,      // morphine, into his own arm, into a teammate
    InjectMate,
    Whistle,     // the Officer's, up to his mouth
    Charge,      // the bayonet levelled, for as long as he runs; then into the man
    Thrust,
    Mortar       // crouched at the trench mortar, for as long as he serves it (MortarGun has where his hands are)
}

public struct HeldPose
{
    public float x, y, z;
    public float pitch, yaw, roll;

    public float rightToBolt; // 0 = right hand on the grip, 1 = on the bolt handle
    public float boltLift;    // 0..1 handle turned up
    public float boltPull;    // 0..1 bolt drawn back
    public float pump;        // 0..1 the pump drawn back, the left hand with it
    public float open;        // 0..1 the breech held open by itself, its magazine out
    public float leftToLoad;  // 0 = left hand where it rests, 1 = at the loading point
    public float leftToPouch; // 1 = at his belt, for the next rounds
    public float loadPush;    // 0..1 pressing rounds in
    public bool holding;      // clip, shell or magazine in the left hand
    public float swing;       // 1 = both hands on the tool to strike with it (ToolShape)
    public float swingDown;   // 0 = over the shoulder, 1 = landed
    public float leftToFace;  // 1 = the left hand at his gas mask
    public float wrap;        // 1 = winding a bandage round his left forearm
    public float reach;       // 1 = hands on the man in front of him
    public bool bothReach;    // the right one too, with what is in it
    public float toMouth;     // 1 = what is in the right hand is at his lips
    public float circle;      // degrees: where the winding hand is
    public float level;       // 1 = for others: the barrel level, straight ahead of him
    public float cant;        // 1 = the gun turned over to be loaded (how far: WeaponVisuals.HandGrips)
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
            pump = a.pump + (b.pump - a.pump) * t,
            open = a.open + (b.open - a.open) * t,
            leftToLoad = a.leftToLoad + (b.leftToLoad - a.leftToLoad) * t,
            leftToPouch = a.leftToPouch + (b.leftToPouch - a.leftToPouch) * t,
            loadPush = a.loadPush + (b.loadPush - a.loadPush) * t,
            holding = t < 0.5f ? a.holding : b.holding,
            cant = a.cant + (b.cant - a.cant) * t,
            level = a.level + (b.level - a.level) * t,
            swing = a.swing + (b.swing - a.swing) * t,
            swingDown = b.swingDown,
            leftToFace = a.leftToFace + (b.leftToFace - a.leftToFace) * t,
            wrap = a.wrap + (b.wrap - a.wrap) * t,
            reach = a.reach + (b.reach - a.reach) * t,
            circle = b.circle,
            toMouth = a.toMouth + (b.toMouth - a.toMouth) * t,
            bothReach = b.bothReach,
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
        && rightToBolt == 0f && pump == 0f && open == 0f && leftToLoad == 0f && leftToPouch == 0f && cant == 0f && swing == 0f
        && leftToFace == 0f && wrap == 0f && reach == 0f && level == 0f && !released;
}

public static class HeldActionRules
{
    // Same as PlayerItemSlots.switchTime: the item is up when it can be used.
    public const float DrawSeconds = 0.35f;

    // A tool strikes this long after the click: the damage, the dig and both
    // animations go by it, so whoever is swung at sees all of the wind-up.
    public const float SwingHitSeconds = 0.45f;
    private const float SwingRaised = 0.34f; // shares of the whole swing
    private const float SwingStrike = 0.5f;
    private const float SwingRest = 0.58f;
    public const float SwingSeconds = SwingHitSeconds / SwingStrike;

    public const float ThrowSeconds = 0.55f;

    // Share of the throw at which the grenade leaves the hand.
    public const float ThrowRelease = 0.28f;

    // The bolt is worked this long after the shot (the recoil settles first).
    public const float BoltDelay = 0.1f;

    // A pump shotgun: back and forth, done before the next shot can go.
    public const float PumpDelay = 0.14f;
    public const float PumpSeconds = 0.5f;
    public static float PumpTakes(float interval) => Clamp(interval - PumpDelay - 0.01f, 0.2f, PumpSeconds); // quicker on one that fires faster
    public const float PumpOpen = 0.4f; // share of it at which the case comes out

    // Moments that are heard as well (GunSoundRules), as shares of the action: the bolt all
    // the way back after a shot; a clip loaded; a magazine changed; one round pushed in.
    public const float BoltBack = 0.46f;
    public const float ClipBoltOpen = 0.19f, ClipHome = 0.64f, ClipBoltShut = 0.88f;
    public const float MagazineOut = 0.22f, MagazineHome = 0.76f, MagazineBreechShut = 0.88f;
    public const float RoundHome = 0.82f;

    // A reload broken off: his hands are back where they belong after this long.
    public const float BreakOffSeconds = 0.2f;

    // Wind-up while a grenade is cooked (held at full weight): up beside his
    // head, never back into his face.
    public static readonly HeldPose Cook = new HeldPose { x = 0.09f, y = 0.09f, z = 0.09f, pitch = 24f, roll = 12f };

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
    // magazine: the gun has one that comes out.
    public static HeldPose Evaluate(HeldAction action, float t, int strokes = 1, bool boltAction = false, bool magazine = false)
    {
        switch (action)
        {
            case HeldAction.Bolt: return Bolt(Clamp01(t));
            case HeldAction.Pump: return Pump(Clamp01(t));
            case HeldAction.Reload:
                return boltAction ? ReloadClip(Clamp01(t)) : magazine ? ReloadMagazine(Clamp01(t)) : ReloadRounds(Clamp01(t), Math.Max(1, strokes));
            case HeldAction.Draw: return Draw(Clamp01(t));
            case HeldAction.Swing: return Swing(Clamp01(t));
            case HeldAction.Throw: return Throw(Clamp01(t));
            case HeldAction.Mask:
            case HeldAction.Unmask:
            case HeldAction.Bandage:
            case HeldAction.BandageMate:
            case HeldAction.Revive:
            case HeldAction.Inject:
            case HeldAction.InjectMate:
            case HeldAction.Whistle:
            case HeldAction.Charge:
            case HeldAction.Thrust:
            case HeldAction.Mortar:
            case HeldAction.Build: return Hands(action, Clamp01(t));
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
            boltPull = Window(t, 0.32f, BoltBack, 0.54f, 0.68f)
        };
    }

    // The left hand jerks it back, the muzzle comes up a little, and home again.
    private static HeldPose Pump(float t)
    {
        float busy = Window(t, 0f, 0.3f, 0.6f, 1f);
        return new HeldPose
        {
            pump = Window(t, 0.08f, PumpOpen, 0.5f, 0.86f),
            y = -0.012f * busy,
            z = -0.012f * busy,
            pitch = 3.5f * busy,
            roll = -5f * busy
        };
    }

    // A bolt action: bolt open, a clip out of the pouch, pressed in from the
    // top, bolt shut. One hand is on the rifle at any time.
    private static HeldPose ReloadClip(float t)
    {
        HeldPose pose = new HeldPose { cant = Window(t, 0f, 0.12f, 0.88f, 1f) };
        pose.rightToBolt = Window(t, 0.02f, 0.1f, 0.19f, 0.26f) + Window(t, 0.74f, 0.82f, 0.92f, 1f);
        pose.boltLift = Window(t, 0.1f, 0.13f, 0.88f, 0.91f);
        pose.boltPull = Window(t, 0.13f, ClipBoltOpen, 0.82f, ClipBoltShut);
        pose.leftToPouch = Window(t, 0.22f, 0.34f, 0.39f, 0.53f);
        pose.leftToLoad = Window(t, 0.39f, 0.53f, 0.66f, 0.77f);
        pose.loadPush = Window(t, 0.54f, ClipHome, 0.66f, 0.77f);
        pose.holding = t > 0.36f && t < 0.655f;
        return pose;
    }

    // The empty magazine out and down to the belt, a full one up and home.
    private static HeldPose ReloadMagazine(float t)
    {
        HeldPose pose = new HeldPose { cant = Window(t, 0f, 0.15f, 0.82f, 1f) };
        pose.leftToLoad = Window(t, 0.02f, 0.16f, 0.24f, 0.4f) + Window(t, 0.46f, 0.64f, 0.8f, 0.95f);
        pose.leftToPouch = Window(t, 0.24f, 0.4f, 0.46f, 0.64f);
        pose.loadPush = Window(t, 0.02f, 0.03f, 0.19f, 0.25f) + Window(t, 0.66f, MagazineHome, 0.8f, 0.95f);
        pose.holding = t > 0.18f && t < 0.765f;
        pose.open = Window(t, 0f, 0.05f, 0.85f, MagazineBreechShut);
        return pose;
    }

    // What the shot itself drives back: 0 to 1 and home again, seconds after it.
    public const float KickSeconds = 0.13f;

    public static float Kick(float seconds)
    {
        const float back = 0.03f;
        return seconds <= 0f || seconds >= KickSeconds ? 0f : seconds < back ? EaseOut(seconds / back) : 1f - Ease((seconds - back - 0.015f) / (KickSeconds - back - 0.015f));
    }

    // One round after the other: each goes home just before it is counted, at
    // the end of its share of the time. The first few come from the belt, the
    // hand only dips for the ones after.
    private static HeldPose ReloadRounds(float t, int strokes)
    {
        float at = t * strokes;
        int n = Math.Min(strokes - 1, (int)at);
        float u = at - n;
        bool first = n == 0, last = n == strokes - 1;

        HeldPose pose = new HeldPose { cant = Window(at, 0f, 0.3f, strokes - 0.2f, strokes) };
        pose.leftToPouch = first ? Window(u, 0f, 0.28f, 0.36f, 0.62f) : 0.35f * (1f - Ease((u - 0.3f) / 0.3f));
        pose.leftToLoad = Ease((u - 0.36f) / 0.28f) * (last ? 1f - Ease((u - 0.88f) / 0.12f) : 1f);
        pose.loadPush = Window(u, 0.66f, RoundHome, 0.88f, 1f);

        if (!first)
        {
            pose.leftToLoad = Math.Max(pose.leftToLoad, 1f - Ease(u / 0.26f));
        }

        pose.holding = u > (first ? 0.32f : 0.24f) && u < 0.84f;

        if (t <= 0f || t >= 1f)
        {
            return default;
        }

        return pose;
    }

    private static HeldPose Draw(float t)
    {
        return HeldPose.Lerp(Lowered, default, EaseOut(t));
    }

    public static bool IsHands(HeldAction action) => action >= HeldAction.Mask && action <= HeldAction.Revive
        || action >= HeldAction.Build && action <= HeldAction.Mortar;

    // What his hands are busy with for a while: it is done at HandsDone of the
    // time, then they ease back.
    public const float HandsDone = 0.88f;

    public static float HandsSeconds(HeldAction action)
    {
        float done = action == HeldAction.Bandage ? FieldKitRules.BandageSeconds(false)
            : action == HeldAction.BandageMate ? FieldKitRules.BandageSeconds(true)
            : action == HeldAction.Inject ? BoostRules.InjectSeconds(false)
            : action == HeldAction.InjectMate ? BoostRules.InjectSeconds(true)
            : action == HeldAction.Whistle ? WhistleSeconds
            : action == HeldAction.Charge ? ChargeRules.Seconds + ChargeRules.Grace
            : action == HeldAction.Thrust ? ChargeRules.TakedownSeconds
            : action == HeldAction.Mortar ? LongestServedSeconds
            : action == HeldAction.Revive ? ReviveSeconds : action == HeldAction.Build ? LongestWorkSeconds : GasRules.MaskSeconds;
        return done / HandsDone;
    }

    // He stops early: where in the motion he goes on, so that the hands ease
    // back from where they are.
    public static float HandsStopAt(HeldAction action, float t)
    {
        float there = Math.Min(1f, Clamp01(t) * HandsSeconds(action) / HandsUpSeconds);
        return Math.Max(t, HandsDone + (1f - there) * (1f - HandsDone));
    }

    private const float HandsUpSeconds = 0.3f;
    private const float LongestWorkSeconds = 240f;
    private const float LongestServedSeconds = 7200f;
    public const float WorkBeatSeconds = 0.55f; // a blow and the sound it makes (FortificationBuilder)
    public const float WhistleSeconds = 1.2f; // up, one long blow (ProceduralAudio.Whistle), down
    public const float WhistleUp = 0.22f;     // seconds till it sounds
    public const float ReviveSeconds = 3f; // how long the key is held (ReviveInteractor)

    private static HeldPose Hands(HeldAction action, float t)
    {
        float seconds = t * HandsSeconds(action);
        float busy = Math.Min(Ease(seconds / HandsUpSeconds), 1f - Ease((t - HandsDone) / (1f - HandsDone)));

        switch (action)
        {
            // Out of the pouch and up to his face; off again: down into it.
            case HeldAction.Mask:
                return new HeldPose { leftToPouch = Window(t, 0f, 0.2f, 0.28f, 0.5f), leftToFace = Math.Min(busy, Ease((t - 0.28f) / 0.24f)) };

            case HeldAction.Unmask:
                return new HeldPose { leftToFace = Window(t, 0f, 0.2f, 0.36f, 0.58f), leftToPouch = Window(t, 0.3f, 0.5f, 0.68f, 1f) };

            // Round and round the arm, a turn in 0.8 s.
            case HeldAction.Bandage: return new HeldPose { wrap = busy, circle = seconds / 0.8f * 360f };
            // Held to it, with a slow push of the thumb; not wound round it.
            case HeldAction.Inject: return new HeldPose { wrap = busy, circle = 40f + 25f * Ease(t / HandsDone) };
            case HeldAction.InjectMate: return new HeldPose { reach = busy, bothReach = true, circle = 60f * Ease(t / HandsDone) };
            case HeldAction.Whistle: return new HeldPose { toMouth = Math.Min(Ease(seconds / WhistleUp), busy) };
            case HeldAction.Charge: return Levelled(busy);

            // From there straight in, held, and drawn out again.
            case HeldAction.Thrust:
                HeldPose stab = Levelled(1f - Ease((t - HandsDone) / (1f - HandsDone)));
                float deep = Ease(t / 0.1f) * (1f - Ease((t - 0.5f) / 0.3f));
                stab.z += 0.1f * deep; // twice that in his own view: the arms of others reach no further
                stab.pitch += 4f * deep;
                return stab;

            case HeldAction.Mortar: return new HeldPose { reach = busy, bothReach = true };
            case HeldAction.BandageMate: return new HeldPose { reach = busy, bothReach = true, circle = seconds / 0.6f * 360f };
            case HeldAction.Build: return new HeldPose { reach = busy, circle = seconds / WorkBeatSeconds * 360f };
            default: return new HeldPose { reach = busy, circle = seconds / 1.1f * 360f };
        }
    }

    private static HeldPose Levelled(float w) => new HeldPose { y = -0.03f * w, z = 0.05f * w, pitch = 2f * w, roll = -14f * w, level = w };

    // Where the mask itself is meanwhile, for others to see: on his face, in his
    // left hand, or (neither) in the pouch.
    public static void MaskIs(HeldAction action, float t, out bool onFace, out bool inHand)
    {
        bool on = action == HeldAction.Mask;
        onFace = on ? t >= 0.52f : t < 0.36f;
        inHand = on ? t > 0.24f && t < 0.52f : t >= 0.36f && t < 0.6f;
    }

    private static HeldPose Swing(float t)
    {
        if (t <= 0f || t >= 1f)
        {
            return default;
        }

        SwingAt(t, out float up, out float down, out float back);
        return new HeldPose { swing = up * (1f - back), swingDown = down };
    }

    // A blow with a tool, the same in first person and on the soldier others
    // see: up over the shoulder, down ever faster until it lands (SwingHitSeconds
    // after the click), a moment there, back. Each goes from 0 to 1 in turn.
    public static void SwingAt(float t, out float up, out float down, out float back)
    {
        float u = Clamp01((t - SwingRaised) / (SwingStrike - SwingRaised));
        up = Ease(t / SwingRaised);
        down = u * u;
        back = Ease((t - SwingRest) / (1f - SwingRest));
    }

    private static HeldPose Throw(float t)
    {
        var release = new HeldPose { x = -0.1f, y = 0.09f, z = 0.3f, pitch = -32f, roll = -6f, released = true };
        var follow = new HeldPose { x = -0.16f, y = -0.26f, z = 0.08f, pitch = -62f, roll = -10f, released = true };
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
