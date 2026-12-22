using System;

// The flight from the deploy map down into the soldier's eyes (SpawnSwoop).
// t runs 0..1 over the flight. The camera slides over the soldier while it
// drops, comes in from just behind and above him, and lifts its view from
// the ground to where he is looking. Pure for unit tests.
public static class SpawnSwoopRules
{
    // The drop is even to the eye rather than in metres: each moment takes
    // the same share off the height, so the ground does not rush up at the
    // end. Metres; larger = more of the time spent high up.
    public const float DropScale = 8f;

    public const float MapNearClip = 5f;

    // Closer than this to his eyes his own body is hidden (metres).
    public const float BodyHideDistance = 1.2f;

    // A click this soon is the one that pressed DEPLOY, not a skip.
    public const float SkipAfterSeconds = 0.15f;

    // 0 before from, 1 after to, eased at both ends.
    public static float Ease(float t, float from, float to)
    {
        float x = to > from ? (t - from) / (to - from) : (t >= to ? 1f : 0f);
        x = Math.Max(0f, Math.Min(1f, x));
        return x * x * (3f - 2f * x);
    }

    // Height over his eyes: startHeight at 0, 0 at 1, always falling.
    public static float Height(float t, float startHeight)
    {
        startHeight = Math.Max(0f, startHeight);
        double full = startHeight + DropScale;
        return (float)Math.Max(0.0, full * Math.Pow(DropScale / full, Ease(t, 0f, 1f)) - DropScale);
    }

    // Share of the way across the map to him; over him well before landing.
    public static float Slide(float t) => Ease(t, 0f, 0.7f);

    // Metres behind him, so the last of the drop is over his shoulder.
    public static float Behind(float t, float height)
    {
        return Math.Min(Math.Max(0f, height) * 0.35f, 4f) * Ease(t, 0.3f, 0.7f);
    }

    // Straight down (90) until he is close, then up to his own view.
    public static float Pitch(float t, float playerPitch)
    {
        return 90f + (playerPitch - 90f) * Ease(t, 0.5f, 1f);
    }

    // Turns the short way round to his heading on the way down.
    public static float Yaw(float t, float mapYaw, float playerYaw)
    {
        float delta = (playerYaw - mapYaw) % 360f;
        if (delta > 180f) delta -= 360f;
        if (delta < -180f) delta += 360f;
        return mapYaw + delta * Ease(t, 0f, 0.75f);
    }

    public static float Zoom(float t) => Ease(t, 0.3f, 1f);

    // The last moments lock onto his exact view (shake and roll included).
    public static float Settle(float t) => Ease(t, 0.85f, 1f);

    // How much of the deploy map's thinner fog is left: gone before the
    // view lifts to the horizon.
    public static float MapFogShare(float t) => 1f - Ease(t, 0f, 0.5f);

    public static float NearClip(float distance, float playerNearClip)
    {
        return Math.Max(playerNearClip, Math.Min(MapNearClip, distance * 0.2f));
    }

    public static bool ShowsBody(float distance) => distance > BodyHideDistance;
}
