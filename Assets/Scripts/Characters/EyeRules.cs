using System;

public enum EyeMood : byte { Calm, Aiming, Startled, Hurt, Downed, Dead, Uneasy, Curious }

// How a pair of cartoon eyes looks: shares of their size at rest, the brows in metres up and
// in degrees (inner ends up = afraid or in pain, down = stern).
public struct EyeLook
{
    public float width, height, pupil, brows, tilt;
    public float cocked;        // metres one brow goes up by itself

    public EyeLook(float width, float height, float pupil, float brows, float tilt = 0f, float cocked = 0f)
    {
        this.width = width;
        this.height = height;
        this.pupil = pupil;
        this.brows = brows;
        this.tilt = tilt;
        this.cocked = cocked;
    }
}

// Round eyes that show what happens to him (the user's idea): an o at rest, a tall 0 with a
// small pupil when something bursts near him, narrow while he aims, a line when shut.
// Learned from Nick Park's Gromit, who has no mouth either: the brows do the acting
// (quizzical, surprised, "uh-oh"), little moves and then held, and no blink without a reason.
// Pure, so it is unit-tested in Tests/. Look only.
public static class EyeRules
{
    public const float Shut = 0.1f;             // of the height: a line
    public const float StartledSeconds = 1.3f, UneasySeconds = 2.2f, HurtSeconds = 0.5f;
    public const float NearMiss = 1.6f;         // metres from his eyes
    private const float UsedToIt = 9f;          // seconds; bullets go by all the time in a fight
    private const float Quick = 22f, Slow = 6f; // shares a second

    public static EyeLook Of(EyeMood mood)
    {
        switch (mood)
        {
            case EyeMood.Aiming: return new EyeLook(1.22f, 0.68f, 0.85f, -0.0022f, -13f);
            case EyeMood.Startled: return new EyeLook(1.14f, 1.55f, 0.42f, 0.0085f, 15f);
            case EyeMood.Hurt: return new EyeLook(1.22f, 0.54f, 0.75f, -0.0025f, -20f);
            case EyeMood.Downed: return new EyeLook(1.2f, 0.68f, 0.9f, 0.0018f, 21f);
            // It is over: did you see that?
            case EyeMood.Uneasy: return new EyeLook(1.18f, 0.92f, 0.72f, 0.0035f, 16f);
            // One brow up at whoever stands before him.
            case EyeMood.Curious: return new EyeLook(1.18f, 0.74f, 0.83f, -0.0032f, -9f, 0.013f);
            case EyeMood.Dead: return new EyeLook(1.1f, Shut, 0f, 0f, 5f);
            default: return new EyeLook(1.18f, 0.8f, 0.83f, 0f);  // not round and no bigger a pupil: the user's wish
        }
    }

    // What counts most comes first.
    public static EyeMood Mood(bool dead, bool downed, float sinceHurt, float sinceStartled, bool aiming, bool curious = false)
    {
        if (dead) return EyeMood.Dead;
        if (sinceHurt < HurtSeconds) return EyeMood.Hurt;
        if (downed) return EyeMood.Downed;
        if (sinceStartled < StartledSeconds) return EyeMood.Startled;
        if (aiming) return EyeMood.Aiming;
        if (sinceStartled < StartledSeconds + UneasySeconds) return EyeMood.Uneasy;
        return curious ? EyeMood.Curious : EyeMood.Calm;
    }

    // Wide open at once, back to rest slowly.
    public static EyeLook Towards(EyeLook now, EyeLook to, float seconds)
    {
        float share = 1f - MathF.Exp(-(to.height > now.height + 0.1f || to.height < 0.4f ? Quick : Slow) * MathF.Max(0f, seconds));
        return new EyeLook(now.width + (to.width - now.width) * share, now.height + (to.height - now.height) * share,
            now.pupil + (to.pupil - now.pupil) * share, now.brows + (to.brows - now.brows) * share, now.tilt + (to.tilt - now.tilt) * share, now.cocked + (to.cocked - now.cocked) * share);
    }

    // A burst always gives him a fright, a bullet only when the last one is a while ago.
    public static bool Frightens(bool burst, float sinceStartled) => burst || sinceStartled > UsedToIt;

    // He blinks as his eyes go somewhere else, the further the surer, or when it has been long;
    // never with a fright in them. dice: 0 to 1.
    public static bool Blinks(float way, float sinceBlink, EyeMood mood, float dice)
    {
        if (mood == EyeMood.Startled || mood == EyeMood.Dead || sinceBlink < 0.8f) return false;
        return sinceBlink > 7f || dice < way * 0.6f;
    }

    // On the lenses of field glasses (LensEyes): round as they are, half shut when he is hurt.
    public static float LensOpen(EyeLook look) => look.height <= 0.3f ? Shut : MathF.Min(1f, look.height / 0.68f);

    public static float LensPupil(EyeLook look) => 0.45f + 0.65f * look.pupil;

    // Above this he shows the round shape, below it the usual one.
    public const float Wide = 1.15f;

    // The pupil's share of its size, so that it fits. top: how much of the upper half of the
    // white the lid leaves free (1 = all of it).
    public static float PupilSize(EyeLook look, float top) => MathF.Min(look.pupil, look.height * MathF.Min(1f, (1f + top) * 0.72f));

    // Never a pupil over the edge of the white. x and y from -1 to 1; the answer in metres.
    // corner: how pointed the eye is at its ends (0 = round).
    public static (float x, float y) Gaze(float x, float y, EyeLook look, float white, float pupil, float top = 1f, float corner = 0f)
    {
        float length = MathF.Sqrt(x * x + y * y);
        if (length > 1f) { x /= length; y /= length; }
        float room = pupil * PupilSize(look, top), middle = white * look.height * (top - 1f) / 2f;
        return (x * MathF.Max(0f, white * look.width - room) * (1f - 0.8f * corner), middle + y * MathF.Max(0f, white * look.height * (top + 1f) / 2f - room));
    }
}
