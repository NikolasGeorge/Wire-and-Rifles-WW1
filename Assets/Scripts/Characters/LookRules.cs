using System;

// Mouse look while zoomed. Without it a 3 degree scope swings the view as
// fast as the 80 degree hip view, about 30 times too fast for what is on
// screen. The look speed is scaled by how much smaller the view is (ratio of
// the tangents of the half angles), so a mouse movement moves things on
// screen about as far as it does at the hip. Pure for unit tests.
public static class LookRules
{
    public const float MinScale = 0.01f;

    // currentFov: the camera's vertical field of view now; referenceFov: the
    // hip field of view (no zoom). 1 when not zoomed in.
    public static float ZoomScale(float currentFov, float referenceFov)
    {
        if (currentFov <= 0f || referenceFov <= 0f || currentFov >= referenceFov)
        {
            return 1f;
        }

        double scale = Math.Tan(currentFov * 0.5 * Math.PI / 180.0) / Math.Tan(referenceFov * 0.5 * Math.PI / 180.0);
        return (float)Math.Max(MinScale, Math.Min(1.0, scale));
    }

    // Binoculars magnify between these shares of what the sniper scope does,
    // one step per notch of the wheel.
    public const float BinocularMinShare = 0.25f;
    public const float BinocularMaxShare = 0.75f;
    public const float BinocularShareStep = 0.1f;

    public static float StepBinocularShare(float share, float scroll)
    {
        float step = scroll > 0f ? BinocularShareStep : scroll < 0f ? -BinocularShareStep : 0f;
        return Math.Max(BinocularMinShare, Math.Min(BinocularMaxShare, share + step));
    }

    // The field of view that magnifies by this share of what scopeFov does.
    public static float FieldOfViewAtShare(float scopeFov, float share)
    {
        double half = Math.Atan(Math.Tan(scopeFov * 0.5 * Math.PI / 180.0) / Math.Max(0.01, share));
        return (float)(half * 2.0 * 180.0 / Math.PI);
    }

    // The trench periscope (the Scout's): two mirrors and little glass, so it magnifies less
    // than the binoculars do; its upper mirror is so many metres over his eyes.
    public const float PeriscopeLeast = 1.5f, PeriscopeMost = 4f, PeriscopeStep = 0.5f;
    public const float PeriscopeUp = 0.75f;

    public static float StepPeriscope(float times, float scroll)
    {
        float step = scroll > 0f ? PeriscopeStep : scroll < 0f ? -PeriscopeStep : 0f;
        return Math.Max(PeriscopeLeast, Math.Min(PeriscopeMost, times + step));
    }

    // free: metres of air over his eyes. Under a roof it goes up only so far.
    public static float PeriscopeLift(float free) => Math.Max(0f, Math.Min(PeriscopeUp, free - 0.05f));

    // The field of view that shows everything so many times as large as at hipFov.
    public static float FieldOfViewAt(float hipFov, float times)
    {
        double half = Math.Atan(Math.Tan(hipFov * 0.5 * Math.PI / 180.0) / Math.Max(1f, times));
        return (float)(half * 2.0 * 180.0 / Math.PI);
    }

    // The zoom scale times the player's Aim Sensitivity setting, which only
    // applies while zoomed in.
    public static float LookScale(float currentFov, float referenceFov, float aimSensitivity)
    {
        float zoom = ZoomScale(currentFov, referenceFov);
        return zoom < 1f ? zoom * aimSensitivity : 1f;
    }
}
