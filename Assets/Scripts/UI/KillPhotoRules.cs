using System;

// How the last kill is photographed (KillPhotos takes the picture): no Unity
// in here, so the test project compiles it.
public static class KillPhotoRules
{
    // Through the eyes of the man who did it, this long after the hit; at once
    // when the one who falls drops out of his sight before that.
    public const float ShutterSeconds = 0.5f;
    public const float EarliestSeconds = 0.12f;

    // By a grenade or a shell: while it is still going up.
    public const float BlastShutterSeconds = 0.2f;

    // Killed by gas: when he is down.
    public const float GasShutterSeconds = 1.2f;

    // Through a scope: at once, before he lowers the rifle.
    public const float ScopedShutterSeconds = 0.1f;
    public const float ScopeCircle = 0.86f; // of the height of the picture

    // Where he cannot be seen from there: the fallen man, close.
    public const float FallenFov = 44f;
    public const float FallenMetres = 3.8f;

    private const float ManMetres = 1.9f;
    private const float ShareOfPicture = 0.4f; // a standing man's height in it
    private const float WidestFov = 55f;
    private const float LongestFov = 3.5f;
    private const float ScopeShare = 0.6f;
    private const float LongestScopeFov = 1f;
    private const float ScopeWidest = 15f;

    // As if he looked closely: a far man is drawn nearer, a near one is not.
    public static float EyeFov(float metres) => Fit(metres, ShareOfPicture, LongestFov, WidestFov);

    // He fills most of the circle.
    public static float ScopeFov(float metres) => Fit(metres, ScopeShare, LongestScopeFov, ScopeWidest);

    // His own rifle belongs in the picture, but through a long lens, or a
    // garrison soldier's at the window, it is only a blur over half of it.
    public static float NearClip(bool ownEyes, float fieldOfView) => ownEyes && fieldOfView >= 12f ? 0.05f : 1.5f;

    // Thin enough that he stands out of it however far off he is.
    public static float FogDensity(float density, float metres) => Math.Min(density, 0.55f / Math.Max(1f, metres));

    private static float Fit(float metres, float share, float least, float most)
    {
        double half = Math.Atan(ManMetres * 0.5 / (share * Math.Max(0.1f, metres)));
        return Math.Min(most, Math.Max(least, (float)(half * 360.0 / Math.PI)));
    }

    // followed: this client has the grenade or shell that did it; it may see it
    // burst a moment after the hit, and waits for it that long.
    public static float Shutter(bool scoped, bool followed) => scoped ? ScopedShutterSeconds : followed ? BlastShutterSeconds : ShutterSeconds;

    public static bool TimeToShoot(float sinceHit, float shutter, bool wasSeen, bool isSeen)
    {
        return sinceHit >= shutter || (wasSeen && !isSeen && sinceHit >= EarliestSeconds);
    }

    // Under the picture: who it is, rank and the player's own name, so that
    // everyone knows him.
    public static string Name(string rank, string player) => ((rank ?? "") + " " + (player ?? "")).Trim();

    // And under that. By a garrison soldier: no name to give.
    public static string Caption(string killer)
    {
        return "The last to fall, brought down " + (string.IsNullOrEmpty(killer) ? "from a bunker" : "by " + killer);
    }
}
