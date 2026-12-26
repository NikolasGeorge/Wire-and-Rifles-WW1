using System;

// Whose flag flies over an objective, and how high (ObjectiveFlag): the owner's comes down as the point
// is taken from him, the other side's goes up as it takes it. Unit-tested.
public static class FlagRules
{
    // control: -100 the Central Powers', 100 the Allies'. up: 0 at the foot, 1 at the top. False = none.
    public static bool Flies(float control, out Team whose, out float up)
    {
        up = Math.Min(1f, Math.Abs(control) / 100f);
        whose = up < 0.02f ? Team.Neutral : control > 0f ? Team.AlliedPowers : Team.CentralPowers;
        return whose != Team.Neutral;
    }

    // How far the cloth is out of its plane (metres), along: from the pole, down: from its upper edge.
    // Nothing at the pole, most at the loose end.
    public static float Wave(float along, float down, float time)
    {
        float free = Math.Min(1f, along / 1.1f);
        return free * (0.17f * (float)Math.Sin(2.5f * along - 4.6f * time + 0.5f * down)
            + 0.07f * (float)Math.Sin(5.3f * along - 7.9f * time - 1.3f * down));
    }

    // Degrees under the level that it flies, in a wind of 0 to 1 (WindRules): limp in hardly any.
    public static float Droop(float wind)
    {
        float lack = 1f - Math.Max(0f, Math.Min(1f, wind));
        return 3f + 60f * lack * lack;
    }

    // How far the loose end hangs down: the wind is not always as strong.
    public static float Hangs(float along, float time)
    {
        float wind = 0.5f + 0.3f * (float)Math.Sin(0.37f * time) + 0.2f * (float)Math.Sin(0.91f * time + 1.7f);
        return (0.02f + 0.05f * (1f - wind)) * along * along;
    }
}
