using System;

// How much the Flame Trooper's cloak has taken on the look of what is behind him, like an
// octopus's skin (the user's idea): 0 = its own colours, 1 = all of it. Pure for unit tests.
public static class OctopusRules
{
    public const float Still = 0.3f;        // metres a second: he may breathe and turn
    public const float GoneFrom = 2.9f;     // a walk (3.15) shows him whole, creeping crouched (1.6) half
    public const float ShotShows = 1.5f;    // seconds after his last flame
    public const float SecondsIn = 1.8f, SecondsOut = 0.4f;

    public static float Goal(float speed, float sinceShot, bool alive)
    {
        return !alive || sinceShot < ShotShows ? 0f : Math.Max(0f, Math.Min(1f, (GoneFrom - speed) / (GoneFrom - Still)));
    }

    // It comes slowly and is gone at once.
    public static float Step(float now, float goal, float seconds)
    {
        return goal > now ? Math.Min(goal, now + seconds / SecondsIn) : Math.Max(goal, now - seconds / SecondsOut);
    }
}
