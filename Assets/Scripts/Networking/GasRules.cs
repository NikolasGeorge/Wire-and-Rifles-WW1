using System;

// The Officer's gas: how thick it is, when and where, and what it does to a
// man without his mask. The server (damage) and the clients (what is seen, the
// warning) go by the same numbers. Pure for unit tests.
public struct MaskMoment
{
    public float Hands;   // 1 = both hands at the mask
    public float Raised;  // 0 = down at his belt, 1 = at his face
    public bool InHands;  // to be seen in them: not yet, or no longer, on his face
    public bool Glasses;  // he looks through it
    public float Shut;    // 1 = his eyes are shut
}

public static class GasRules
{
    // Thickens from when it gets to a place, hangs, thins out everywhere at once
    // (Seconds from the first shell).
    public const float BuildSeconds = 7f;
    public const float HoldSeconds = 47f;
    public const float ThinSeconds = 10f;
    public const float Seconds = BuildSeconds + HoldSeconds + ThinSeconds;

    // Health a second at its thickest: about nine seconds to live.
    public const float DamagePerSecond = 11f;
    public const float TickSeconds = 0.5f;

    // Every shell's share of it: over the ground, along the trenches and down
    // into every hole (CloudFlow).
    public static readonly FlowStyle Flow = new FlowStyle { Cell = 1.5f, Reach = 14.5f, Tall = 4f, Least = 2.4f, GrowSeconds = 2.6f, SeepSpeed = 2.5f };

    // It does not stop dead: thinner from this share of its way on.
    public const float ThinsFrom = 0.75f;

    // Higher than this over the ground he is out of it.
    public const float Height = 5f;

    // The garrison's men have theirs on with gas this near, or this soon.
    public const float NearMetres = 15f;
    public const float WarnSeconds = 3f;

    // Seconds to get the mask on or off, hands busy.
    public const float MaskSeconds = 1.4f;

    // Putting it on, as he sees it: the gun goes down, the mask comes up in both
    // hands, he shuts his eyes as it goes over them and looks out through its
    // glasses. Taking it off is the same backwards. Share of the time at which
    // it goes over his eyes.
    private const float OverAt = 0.62f;
    private const float ShutsIn = 0.13f; // seconds
    private const float StaysShut = 0.05f;
    private const float OpensIn = 0.24f;

    public static MaskMoment MaskAt(float seconds, bool puttingOn)
    {
        float t = Math.Max(0f, Math.Min(1f, seconds / MaskSeconds));
        float u = puttingOn ? t : 1f - t;
        float since = seconds - (puttingOn ? OverAt : 1f - OverAt) * MaskSeconds;
        return new MaskMoment
        {
            Hands = HeldActionRules.Window(u, 0f, 0.18f, 0.7f, 0.88f),
            Raised = HeldActionRules.Ease((u - 0.18f) / (OverAt - 0.2f)),
            InHands = u > 0.1f && u < OverAt,
            Glasses = since < 0f ? !puttingOn : puttingOn,
            Shut = since < 0f ? 1f - HeldActionRules.Ease((-since - StaysShut) / ShutsIn) : 1f - HeldActionRules.Ease((since - StaysShut) / OpensIn)
        };
    }

    // 0 to 1. sinceFirst: seconds since the first shell landed; reached: when it
    // got to that place, by the same clock; share: of the way it goes (FlowCell).
    public static float Thickness(float sinceFirst, float reached, float share)
    {
        if (sinceFirst <= reached || sinceFirst >= Seconds || share >= 1f)
        {
            return 0f;
        }

        float time = Math.Min(1f, Math.Min((sinceFirst - reached) / BuildSeconds, (Seconds - sinceFirst) / ThinSeconds));
        return time * Math.Min(1f, (1f - share) / (1f - ThinsFrom));
    }

    public static float Damage(float thickness, bool masked, float seconds)
    {
        return masked || thickness <= 0f ? 0f : DamagePerSecond * Math.Min(1f, thickness) * seconds;
    }
}
