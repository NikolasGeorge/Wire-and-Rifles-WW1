using System;
using System.Collections.Generic;
using System.Globalization;

// What the front page says at the end of a round and how it is typed out: no
// Unity in here, so the test project compiles it. Newspaper draws it.
public struct NewsStory
{
    public string Headline;
    public string Deck; // the line under the headline
    public string Lead; // the round in one breath, under the photograph
}

public static class NewspaperRules
{
    public const string PaperName = "The Front Line Courier"; // no real paper

    public const float SpinSeconds = 0.7f;
    public const float HeadlineLetterSeconds = 0.07f; // slower than the rest
    public const float SecondsPerLetter = 0.045f;
    public const float ReturnSeconds = 0.2f;  // a breath between two lines
    public const float ReadSeconds = 2f;      // left to read once it is typed
    public const float LeaveSeconds = 0.35f;

    public static NewsStory Story(MatchState result, RoundEndReason reason, bool matchOver, int round,
        int alliedWins, int centralWins, bool showScore, int fallen)
    {
        return new NewsStory
        {
            Headline = Headline(result, matchOver),
            Deck = Deck(result, reason),
            Lead = Lead(matchOver, round, alliedWins, centralWins, showScore, fallen)
        };
    }

    private static string Headline(MatchState result, bool matchOver)
    {
        switch (result)
        {
            case MatchState.CentralWin: return matchOver ? "GERMANY VICTORIOUS" : "GERMANY GAINING GROUND";
            case MatchState.AlliedWin: return matchOver ? "VICTORY FOR THE ALLIES" : "ENEMY LINE BROKEN";
            default: return "NO GROUND GAINED";
        }
    }

    private static string Deck(MatchState result, RoundEndReason reason)
    {
        if (result != MatchState.AlliedWin && result != MatchState.CentralWin)
        {
            return "Both sides back where they began";
        }

        bool allied = result == MatchState.AlliedWin;
        string loser = allied ? "German" : "Allied";

        switch (reason)
        {
            case RoundEndReason.TrenchTaken: return loser + " trench falls after bitter fighting";
            case RoundEndReason.SectorsTaken: return "Every " + loser + " position swept away";
            case RoundEndReason.AttackHeld: return loser + " attack beaten off";
            case RoundEndReason.TimeLimit: return loser + " losses the heavier at nightfall";
            default: return loser + " ranks spent, last men fall back";
        }
    }

    private static string Lead(bool matchOver, int round, int alliedWins, int centralWins, bool showScore, int fallen)
    {
        string men = fallen <= 0 ? "Not a man was lost" : fallen == 1 ? "One man fell" : fallen + " men fell";

        if (!showScore)
        {
            return men + " today.";
        }

        return men + " in round " + round + ". " + (matchOver ? "It ends " : "It stands ")
            + "Allied " + alliedWins + ", Central " + centralWins + ".";
    }

    // Real days of 1917, a fresh one each round.
    public static string Dateline(int round, int seed)
    {
        DateTime day = new DateTime(1917, 3, 1).AddDays(Math.Abs(seed % 40) * 5 + Math.Max(0, round));
        return day.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
    }

    // Small print, there to be a newspaper and not to be read.
    private static readonly string[][] items =
    {
        new[] { "THE WEATHER", "Rain, clearing to drizzle by noon, then rain. Mud general. The outlook for the week is more of the same." },
        new[] { "LOST AND FOUND", "Lost, between the canal and the old line, one left boot, size nine. The finder may keep it. The owner has no further use for the right." },
        new[] { "FROM THE KITCHENS", "Stew on Monday, stew on Tuesday. On Wednesday the cook promises a surprise, which is understood to be stew." },
        new[] { "LETTERS", "Sir, the rats in our bay have grown bold and now take their tea with us at four. Might something be done? Yours, a Subscriber." },
        new[] { "SPORT", "The football match arranged for Sunday was given up when the ground was found to have moved in the night." },
        new[] { "NOTICES", "Men are reminded that the bridge is not a safe place to stand about, whichever side it belongs to this morning." },
        new[] { "FOR SALE", "One trench ladder, hardly used. Two rungs wanting. Would suit a short man in no hurry. Apply at the second bay." },
        new[] { "CONCERT PARTY", "The band will play on Friday if the drum is found. Anyone sleeping in it is asked to come forward." },
        new[] { "GARDENING", "Now is the time to lift potatoes. Correspondents at the front report that much of the digging has been done for them." }
    };

    public static string[] SmallPrint(int seed, int column)
    {
        int first = Math.Abs(seed % items.Length);
        return items[(first + column * 2) % items.Length]; // two apart: never the same one twice
    }

    // ---- Setting and typing ----

    // Words set in as few lines as fit, no line much longer than another. A
    // word wider than the page gets a line to itself.
    public static List<string> Wrap(string text, float width, Func<string, float> measure)
    {
        string[] words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        List<string> lines = Fill(words, width, measure);

        if (lines.Count < 2)
        {
            return lines;
        }

        // The narrowest page that still takes no more lines.
        float low = 0f, high = width;

        for (int i = 0; i < 12; i++)
        {
            float middle = (low + high) * 0.5f;
            List<string> tried = Fill(words, middle, measure);

            if (tried.Count <= lines.Count && tried.TrueForAll(line => measure(line) <= width))
            {
                high = middle;
                lines = tried;
            }
            else
            {
                low = middle;
            }
        }

        return lines;
    }

    private static List<string> Fill(string[] words, float width, Func<string, float> measure)
    {
        var lines = new List<string>();
        string line = "";

        foreach (string word in words)
        {
            string longer = line.Length == 0 ? word : line + " " + word;

            if (line.Length > 0 && measure(longer) > width)
            {
                lines.Add(line);
                longer = word;
            }

            line = longer;
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    // When each line starts, one after the other with a breath in
    // between; returns when the last letter is down. The first lines are the
    // headline.
    public static float Schedule(IList<string> lines, int headlineLines, List<float> starts)
    {
        starts.Clear();
        float time = 0f, end = 0f;

        for (int i = 0; i < lines.Count; i++)
        {
            starts.Add(time);
            end = time + lines[i].Length * LetterSeconds(i < headlineLines);
            time = end + ReturnSeconds;
        }

        return end;
    }

    public static float LetterSeconds(bool headline) => headline ? HeadlineLetterSeconds : SecondsPerLetter;

    // Letters of a line on the paper at a moment of the typing. No typist is
    // even: each letter comes up to half a stroke late, always the same ones.
    public static int Typed(string line, float start, float time, float letterSeconds)
    {
        float strokes = (time - start) / letterSeconds;

        if (strokes < 0f)
        {
            return 0;
        }

        int down = Math.Min(line.Length, (int)strokes + 1);
        return down > 1 && strokes < down - 1 + 0.5f * ((down * 37 + line[down - 1] * 13) % 100) / 100f ? down - 1 : down;
    }

    // From the first spin to the page being gone.
    public static float WholeSeconds(float typingSeconds)
    {
        return SpinSeconds + typingSeconds + ReadSeconds + LeaveSeconds;
    }
}
