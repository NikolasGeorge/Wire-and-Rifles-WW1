// What the field telegram says about an objective event, from the local
// player's side. Pure, so it is unit-tested (ObjectiveTelegramRulesTests).
//
// Only news worth a telegram: a point captured (by either side), and the
// enemy starting on a point your team holds or fighting your men on it
// (UNDER ATTACK, a Warning: ObjectiveMessageUI shows it at most once per
// warningRepeatSeconds per point). Taking a point, contests elsewhere, who
// is left after one and a point going neutral show on the objective markers
// and stay silent, so losing a point is two telegrams, taking one is one.
//
// relatedTeam per event (ObjectiveCaptureZone raises them):
//   CaptureStarted   - the team that started taking the point
//   ContestedStarted - the side fighting the owner (Neutral on a neutral point)
//   ContestedEnded   - the team left standing on it (Neutral = nobody)
//   Neutralized      - the team that knocked the owner off it
//   Captured         - the new owner
public enum TelegramTone
{
    Friendly,
    Enemy,
    Contested,
    Neutral
}

public struct TelegramLine
{
    // The sentence is Before + Word + After; Word is inked in the tone's
    // colour. Word == null means say nothing.
    public string Before;
    public string Word;
    public string After;
    public TelegramTone Tone;

    // A warning that can repeat while a fight goes on (UNDER ATTACK); the
    // HUD limits how often it shows per point.
    public bool Warning;

    public bool IsEmpty => string.IsNullOrEmpty(Word);
    public string Text => (Before ?? "") + (Word ?? "") + (After ?? "");

    public static TelegramLine Say(string before, string word, string after, TelegramTone tone)
    {
        return new TelegramLine { Before = before, Word = word, After = after, Tone = tone };
    }

    public static readonly TelegramLine Nothing = new TelegramLine();
}

public static class ObjectiveTelegramRules
{
    // owner = who holds the point when the event arrives; mine = the local
    // player's team (Neutral = not on a team yet: team names are used).
    public static TelegramLine For(ObjectiveEventType eventType, Team relatedTeam, Team owner, Team mine, string letter)
    {
        string point = "OBJECTIVE " + letter;

        if (relatedTeam == Team.Neutral)
        {
            return TelegramLine.Nothing;
        }

        if (mine == Team.Neutral)
        {
            return ForOnlooker(eventType, relatedTeam, point);
        }

        bool ours = relatedTeam == mine;

        switch (eventType)
        {
            case ObjectiveEventType.CaptureStarted:
            case ObjectiveEventType.ContestedStarted:
                if (ours || owner != mine)
                {
                    return TelegramLine.Nothing;
                }

                TelegramLine warning = TelegramLine.Say(point + " ", "UNDER ATTACK", "", TelegramTone.Enemy);
                warning.Warning = true;
                return warning;

            case ObjectiveEventType.Captured:
                return ours
                    ? TelegramLine.Say(point + " ", "CAPTURED", "", TelegramTone.Friendly)
                    : TelegramLine.Say("", "ENEMY CAPTURED", " " + point, TelegramTone.Enemy);
        }

        return TelegramLine.Nothing;
    }

    // Not on a team yet (team screen): captures only, with the team names.
    private static TelegramLine ForOnlooker(ObjectiveEventType eventType, Team relatedTeam, string point)
    {
        if (eventType != ObjectiveEventType.Captured)
        {
            return TelegramLine.Nothing;
        }

        string who = relatedTeam == Team.AlliedPowers ? "ALLIED POWERS" : "CENTRAL POWERS";
        return TelegramLine.Say(who + " ", "CAPTURED", " " + point, TelegramTone.Neutral);
    }
}
