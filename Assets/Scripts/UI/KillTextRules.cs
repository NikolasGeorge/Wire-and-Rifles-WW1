// The line in the middle of the screen as he brings an enemy down: one at a time, and short (he found
// more too spammy). Unit-tested.
public enum Medal : byte { None, Overkill, Executed }

public static class KillTextRules
{
    // Medals (the user's wish), under the line for as long as it stands: one blow of 150 or more, which is all a man
    // has and all he has downed as well; and a man on the ground finished. Not by the same burst that brought him
    // down: he has been down for a second.
    public const float OverkillFrom = 150f, ExecutedAfter = 1f;
    public const int ForOverkill = 50, ForExecuting = 50;
    public const float MedalLands = 0.14f;

    public static Medal MedalFor(float blow, bool dead) => dead && blow >= OverkillFrom - 0.01f ? Medal.Overkill : Medal.None;

    public static Medal MedalForFinishing(float downFor) => downFor >= ExecutedAfter ? Medal.Executed : Medal.None;

    public static string Name(Medal medal) => medal == Medal.Overkill ? "OVERKILL" : medal == Medal.Executed ? "EXECUTED" : "";

    // It comes down on the screen from half as large again.
    public static float MedalSize(float since) => 1f + 0.5f * System.Math.Max(0f, 1f - since / MedalLands);

    public const int ForAMan = 100, ForTheHead = 25, ForPinning = SuppressionRules.AssistPoints, ForSpotting = 100;
    public const float Seconds = 2.4f, FadesIn = 0.1f, FadesOut = 0.4f;

    public static int Points(bool head, Medal medal = Medal.None) =>
        medal == Medal.Executed ? ForExecuting : ForAMan + (head ? ForTheHead : 0) + (medal == Medal.Overkill ? ForOverkill : 0);

    public static string Word(bool dead, bool head) => head ? "HEADSHOT" : dead ? "KILLED" : "DOWNED";

    // Another one while the line still stands: their points together.
    public static int Together(int shown, float since, int points) => since < Seconds ? shown + points : points;

    public static float Opacity(float since)
    {
        if (since < 0f || since >= Seconds) return 0f;
        float comes = since / FadesIn, goes = (Seconds - since) / FadesOut;
        return System.Math.Min(1f, System.Math.Min(comes, goes));
    }
}
