using System;

// How a bullet is seen in the air: a short bright streak that flies with it, every round of
// every gun (the user's wish: he is to see where his bullets go, at long range above all).
// Look only.
public static class TracerRules
{
    public const float Length = 13f, Thick = 0.05f;       // metres

    // The glow round it, times its width.
    public const float Glow = 4f;

    // As wide as a line on the screen at the least, or a far one is not drawn at all.
    public const float WidthPerMetre = 0.0042f;
    public const float UsualFieldOfView = 80f;

    // His own begins a little before the barrel: right at the eye it was a beam.
    public const float OwnFrom = 2.5f;

    // From where to where on its way, metres from the muzzle, seconds after the shot. It ends
    // where the bullet strikes and runs into it there. False: it is over. Its first frame is
    // always drawn, however short the way.
    public static bool Span(float distance, float speed, float seconds, float length, float begins, out float from, out float to)
    {
        float head = Math.Max(0f, seconds) * speed + length;
        from = Math.Max(begins, head - length);
        to = Math.Min(distance, head);
        return from < to;
    }

    // The same on the screen through a scope: without the field of view it was a beam there.
    public static float Width(float metresAway, float fieldOfView)
    {
        double zoom = Math.Tan(fieldOfView * Math.PI / 360.0) / Math.Tan(UsualFieldOfView * Math.PI / 360.0);
        return Math.Max(Thick, metresAway * WidthPerMetre * (float)zoom);
    }
}
