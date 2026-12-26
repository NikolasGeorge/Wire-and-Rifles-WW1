using System;

// The film of the last kill that runs where the front page's picture goes and
// stops on the photograph (KillFilm shows it, SoldierTracks remembers what
// happened): how long, how close, how steady. Times are seconds from the hit.
// No Unity in here, so the test project compiles it.
// What brought him down: a grenade or a shell is followed on its way to him.
public enum KillCause : byte
{
    Shot,
    Grenade,
    Shell,
    Gas // nothing to follow, and nobody was looking: the man himself, close
}

public static class KillFilmRules
{
    public const float SecondsBefore = 3f;   // seen on the page before the hit
    public const float ShortestSeconds = 1f; // less was recorded: the photograph alone
    public const float KeepSeconds = 5.5f;   // remembered of every man
    public const float SampleSeconds = 0.05f;
    public const float FrameSeconds = 1f / 18f; // as the newsreels ran
    public const int MostOthers = 6;         // men in it besides the two
    public const float WidestFov = 55f;
    public const float FlashSeconds = 0.3f;  // the shutter, between film and photograph

    private const float SettleSeconds = 0.3f;
    private const float ClosingFrom = -2.2f;
    private const float ClosedAt = -0.5f;

    // It is rolling already while the page is still spinning in.
    public static float StartsAt(float recordedFrom, float spinLeft) => Math.Max(recordedFrom, -(SecondsBefore + Math.Max(0f, spinLeft)));

    public static bool WorthShowing(float recordedFrom) => recordedFrom <= -ShortestSeconds;

    // 0 = he looks where he looked, 1 = the picture is on the other man. A far
    // man would never be found in it otherwise.
    public static float Closeness(float time) => Smooth((time - ClosingFrom) / (ClosedAt - ClosingFrom));

    // Zooms at an even rate for the eye.
    public static float Fov(float close, float closeness)
    {
        return (float)(WidestFov * Math.Pow(Math.Max(0.1f, close) / WidestFov, Clamp01(closeness)));
    }

    // How far off the other man the view may still point, in degrees. In a
    // scope he is in the circle from the start.
    public static float Slack(float fieldOfView, float closeness, bool scoped)
    {
        float open = 1f - Clamp01(closeness);
        return scoped ? fieldOfView * 0.3f * open : 180f * open * open;
    }

    // Comes to rest exactly where the photograph was taken from.
    public static float Settled(float time, float end) => Smooth((time - (end - SettleSeconds)) / SettleSeconds);

    // The kick of a shot in the view, in shares of its height.
    public static float Kick(float sinceShot) => sinceShot < 0f || sinceShot > 0.4f ? 0f : (float)(0.05 * Math.Exp(-sinceShot * 9.0));

    // 1 = white, 0 = gone.
    public static float Flash(float sinceStopped)
    {
        float left = 1f - Clamp01(sinceStopped / FlashSeconds);
        return left * left;
    }

    // ---- Behind a grenade or a shell ----

    public const float FollowFov = 50f;
    public const float BlastReach = 90f; // of him: other shells further off are left out
    private const float ArriveSeconds = 0.55f;
    private const float LeaveHandSeconds = 0.35f;

    // From what the kill feed says of it (PlayerNetworkSetup.GrenadeKillLabel,
    // StrikeRules).
    public static KillCause CauseOf(string method)
    {
        if (string.IsNullOrEmpty(method))
        {
            return KillCause.Shot;
        }

        if (method == "Gas" || method == "Gas shell" || method == "Gas grenade")
        {
            return KillCause.Gas;
        }

        if (method.EndsWith(" grenade", StringComparison.Ordinal) || method == "Incendiary")
        {
            return KillCause.Grenade;
        }

        if (method == MortarRules.KillLabel)
        {
            return KillCause.Shell;
        }

        for (int i = 0; i < StrikeRules.Count; i++)
        {
            if (StrikeRules.Get((StrikeType)i).KillLabel == method)
            {
                return KillCause.Shell;
            }
        }

        return KillCause.Shot;
    }

    // Metres the camera keeps behind it.
    public static float FollowMetres(bool shell) => shell ? 4f : 1.8f;

    // Out of the thrower's eyes and after it.
    public static float LeftTheHand(float sinceThrown) => Smooth(sinceThrown / LeaveHandSeconds);

    // It pulls up as the thing comes down: at rest where the photograph is
    // taken from when it bursts (time 0). A grenade that lies still sooner
    // (restsAt) is left lying, with the man over it in the picture.
    public static float Arrived(float time, float restsAt = 0f) => Smooth((time - Math.Min(-ArriveSeconds, restsAt)) / ArriveSeconds);

    // How far from the spot between the blast and the man the photograph is
    // taken: both of them in it.
    public static float BlastMetres(float gap, bool shell) => Math.Min(18f, (shell ? 9f : 5.5f) + Math.Max(0f, gap) * 0.7f);

    // Wide enough for the two of them, spread degrees apart.
    public static float BlastFov(float spread) => Math.Max(26f, Math.Min(FollowFov, (Math.Max(0f, spread) * 1.3f + 20f) / 1.7f));

    // A blast lights up the picture.
    public static float BlastFlash(float sinceBlast) => sinceBlast < 0f || sinceBlast > 0.08f ? 0f : 0.6f * (1f - sinceBlast / 0.08f);

    // Another man worth having in the film: along = metres from the killer
    // towards the one he brings down, aside = metres off that line.
    public static bool InPicture(float along, float aside, float length)
    {
        return along > -2f && along < length + 40f && aside < 3f + Math.Max(0f, along) * 0.5f;
    }

    private static float Clamp01(float x) => Math.Max(0f, Math.Min(1f, x));

    private static float Smooth(float x)
    {
        x = Clamp01(x);
        return x * x * (3f - 2f * x);
    }
}
