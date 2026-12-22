using System;

// The man a player is for one life: rank, a made-up name and an age, all from
// a seed the server picks at the spawn, so every client (and the cross he may
// get) has the same man without sending any of it. Pure for unit tests.
public struct Soldier
{
    public string Rank;
    public string First;
    public string Last;
    public int Age;

    // "Pte. Thomas Ashworth, 22"
    public string FullLine => Rank + " " + First + " " + Last + ", " + Age;

    // "Pte. T. Ashworth, 22"
    public string ShortLine => Rank + " " + First.Substring(0, 1) + ". " + Last + ", " + Age;
}

public static class SoldierNames
{
    private static readonly string[] BritishFirst =
    {
        "Albert", "Alfred", "Arthur", "Bertie", "Cecil", "Charles", "Edwin", "Ernest", "Frank", "Fred", "George", "Harold",
        "Harry", "Henry", "Herbert", "Jack", "James", "John", "Joseph", "Leonard", "Percy", "Reginald", "Robert", "Sidney",
        "Stanley", "Thomas", "Victor", "Walter", "Wilfred", "William"
    };

    private static readonly string[] BritishLast =
    {
        "Ashworth", "Atkins", "Barlow", "Bickerstaff", "Birch", "Booth", "Bradshaw", "Clegg", "Cartwright", "Crossley",
        "Dawson", "Eccles", "Fairclough", "Fletcher", "Garside", "Greaves", "Hadley", "Hartley", "Holroyd", "Ibbotson",
        "Jessop", "Kershaw", "Langley", "Marsden", "Naylor", "Ogden", "Pickles", "Pritchard", "Rawlins", "Sowerby",
        "Tattersall", "Thackeray", "Turnbull", "Uttley", "Wainwright", "Whitlock", "Wilkes", "Yardley"
    };

    private static readonly string[] GermanFirst =
    {
        "Albert", "August", "Bernhard", "Bruno", "Emil", "Erich", "Ernst", "Ferdinand", "Franz", "Friedrich", "Fritz",
        "Georg", "Gustav", "Hans", "Heinrich", "Hermann", "Hugo", "Johann", "Josef", "Karl", "Konrad", "Kurt", "Ludwig",
        "Max", "Otto", "Paul", "Richard", "Rudolf", "Walter", "Wilhelm"
    };

    private static readonly string[] GermanLast =
    {
        "Albrecht", "Baumann", "Beck", "Brandt", "Dietrich", "Ebner", "Engel", "Fiedler", "Gerlach", "Haas", "Hartmann",
        "Heller", "Jansen", "Kaufmann", "Keller", "Kessler", "Klein", "Kraft", "Lange", "Lindner", "Maurer", "Neumann",
        "Pohl", "Reuter", "Richter", "Riedel", "Sauer", "Scholz", "Seidel", "Stein", "Thiele", "Ulrich", "Vogt", "Wagner",
        "Weber", "Winkler", "Zeller", "Ziegler"
    };

    public static Soldier Get(Team team, PlayerClass playerClass, int seed)
    {
        uint state = (uint)seed * 2654435761u + 0x9E3779B9u;
        bool german = team == Team.CentralPowers;

        // The lower of two draws: most of them were young.
        int age = 18 + Math.Min(Next(ref state, 15), Next(ref state, 22));

        return new Soldier
        {
            Rank = RankOf(german, playerClass),
            First = Pick(ref state, german ? GermanFirst : BritishFirst),
            Last = Pick(ref state, german ? GermanLast : BritishLast),
            Age = age
        };
    }

    private static string RankOf(bool german, PlayerClass playerClass)
    {
        switch (playerClass)
        {
            case PlayerClass.Officer: return german ? "Ltn." : "2nd Lt.";
            case PlayerClass.Support: return german ? "Gefr." : "L/Cpl.";
            case PlayerClass.Engineer: return german ? "Pion." : "Spr.";
            case PlayerClass.Scout: return german ? "J\u00e4g." : "Pte.";
            default: return german ? "Musk." : "Pte.";
        }
    }

    // ---- What is said of him at the end ----

    // {0} = the number in words, {1} = the same as "twice", "three times".
    // Kept to a glance: there are two seconds to read it. Every wording for
    // more than one gives the number, so it can be read back as the stat.
    private static readonly string[] RevivedOne =
    {
        "Brought a man home.", "Got a man back on his feet.", "One man lives because of him.", "Left no man behind.",
        "Went back for a man.", "One man owes him his life.", "Carried a man out.", "Gave one man another day.",
        "Saved a man."
    };

    private static readonly string[] RevivedMany =
    {
        "Brought {0} men home.", "Got {0} men back up.", "{0} men live because of him.", "Pulled {0} men out.",
        "Went back for {0} men.", "{0} men owe him their lives.", "Carried {0} men out.", "Gave {0} men another day.",
        "Saved {0} men.", "Cheated death for {0} men."
    };

    private static readonly string[] KilledOne =
    {
        "Took one of theirs with him.", "Stopped one of theirs.", "Got one of them first.", "Left them one man short.",
        "One of theirs fell to him.", "Made one of them pay.", "Did not go alone.", "Cost them a man."
    };

    private static readonly string[] KilledMany =
    {
        "Took {0} of theirs with him.", "Stopped {0} of theirs.", "Got {0} of them first.", "Left them {0} men short.",
        "{0} of theirs fell to him.", "Made {0} of them pay.", "{0} of them went before him.", "Cost them {0} men.",
        "They paid {0} men for him."
    };

    private static readonly string[] TookOne =
    {
        "Helped take a position.", "Won a piece of ground.", "Moved the line forward.", "Gained a little ground.",
        "Was there when it was taken.", "The line moved with him.", "Took one position."
    };

    private static readonly string[] TookMany =
    {
        "Helped take {0} positions.", "Won ground {1}.", "Moved the line forward {1}.", "Gained ground {1}.",
        "{0} positions fell to him.", "Pushed the line on {1}.", "Took {0} positions.", "Broke through {1}."
    };

    private static readonly string[] Brief =
    {
        "Less than a minute at the front.", "His first minute was his last.", "He had only just arrived.",
        "Barely saw the front.", "Hardly had time to look up.", "It was over before it began.",
        "Never got his bearings.", "No time to learn his name."
    };

    private static readonly string[] LastedOne =
    {
        "A minute at the front.", "He lasted a minute.", "He was given one minute.", "One minute, and no more.",
        "Held on for a minute.", "His war lasted a minute.", "Saw a minute of it."
    };

    private static readonly string[] LastedMany =
    {
        "{0} minutes at the front.", "He lasted {0} minutes.", "He was given {0} minutes.", "{0} minutes, and no more.",
        "Held on for {0} minutes.", "His war lasted {0} minutes.", "Saw {0} minutes of it."
    };
    // One line from this life's stats: the highest of them, and only that
    // one. Level, the rarer deed is told (revives, captures, kills). With
    // nothing to his name it is how long he had. variation: any number; the
    // next one along uses other words.
    public static string Epitaph(int variation, float secondsAlive, int kills, int revives, int captures)
    {
        if (revives > 0 && revives >= captures && revives >= kills)
        {
            return Tell(RevivedOne, RevivedMany, variation, revives);
        }

        if (captures > 0 && captures >= kills)
        {
            return Tell(TookOne, TookMany, variation, captures);
        }

        if (kills > 0)
        {
            return Tell(KilledOne, KilledMany, variation, kills);
        }

        int minutes = (int)(Math.Max(0f, secondsAlive) / 60f);
        return minutes < 1 ? Vary(Brief, variation) : Tell(LastedOne, LastedMany, variation, minutes);
    }
    private static string Tell(string[] one, string[] many, int variation, int count)
    {
        if (count == 1)
        {
            return Vary(one, variation);
        }

        return Capital(string.Format(Vary(many, variation), Words(count), Times(count)));
    }

    private static string Vary(string[] from, int variation)
    {
        int at = (variation % from.Length + from.Length) % from.Length;
        return from[at];
    }


    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

    private static string Times(int number) => number == 2 ? "twice" : Words(number) + " times";

    private static readonly string[] Small =
    {
        "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen",
        "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty"
    };

    private static string Words(int number) => number >= 0 && number < Small.Length ? Small[number] : number.ToString();
    private static string Pick(ref uint state, string[] from) => from[Next(ref state, from.Length)];

    // xorshift: the same on every machine and runtime.
    private static int Next(ref uint state, int below)
    {
        if (state == 0u)
        {
            state = 0x6D2B79F5u;
        }

        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (int)(state % (uint)below);
    }
}
