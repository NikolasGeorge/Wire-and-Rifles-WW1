using System;

// Round and match rules with no Unity or Fish-Net dependency, so the test
// project can compile this file directly. TeamTicketManager drives the flow
// and replicates it; this file only decides.
//
// The three enums are synced by Fish-Net as bytes, so their numeric values
// are part of the network protocol (pinned in WireProtocolTests).

// Result of the current round. InProgress while it is still being fought.
public enum MatchState : byte
{
    InProgress = 0,
    AlliedWin = 1,
    CentralWin = 2,
    Draw = 3
}

// Where the server is in the round cycle:
//
//   Warmup -> PreRound -> Live -> RoundOver -> PreRound -> Live -> ...
//                                 MatchOver -> PreRound (fresh match)
//
// Live is 0 on purpose: it is the default value, so an offline game and a
// client that has not received the first sync both behave like the old
// single-round game.
public enum RoundPhase : byte
{
    Live = 0,
    Warmup = 1,
    PreRound = 2,
    RoundOver = 3,
    MatchOver = 4
}

public enum RoundEndReason : byte
{
    None = 0,
    Tickets = 1,
    TimeLimit = 2,

    // Attack and Secure: the attackers took the last sector.
    SectorsTaken = 3,

    // Attack and Secure: the sector clock ran out with no attacker on a point.
    AttackHeld = 4,

    // Front Line: a side took the enemy's trench.
    TrenchTaken = 5
}

public static class RoundRules
{
    // Deaths and objective bleed only cost tickets in a live round. Warmup
    // is free practice; everything else happens between rounds.
    public static bool CountsTickets(RoundPhase phase)
    {
        return phase == RoundPhase.Live;
    }

    // Warmup keeps captures working so a lone host can still test them; the
    // world resets before the first real round anyway.
    public static bool AllowsCapture(RoundPhase phase)
    {
        return phase == RoundPhase.Live || phase == RoundPhase.Warmup;
    }

    // During PreRound the deploy screen holds everyone back so the round
    // starts with both teams spawning together.
    public static bool AllowsSpawn(RoundPhase phase)
    {
        return phase == RoundPhase.Live || phase == RoundPhase.Warmup;
    }

    public static bool IsRoundDecided(RoundPhase phase)
    {
        return phase == RoundPhase.RoundOver || phase == RoundPhase.MatchOver;
    }

    public static bool HasEnoughPlayers(int connectedPlayers, int minPlayersToStart)
    {
        return connectedPlayers >= Math.Max(1, minPlayersToStart);
    }

    public static MatchState ResultForTicketLoss(Team teamOutOfTickets)
    {
        switch (teamOutOfTickets)
        {
            case Team.AlliedPowers:
                return MatchState.CentralWin;
            case Team.CentralPowers:
                return MatchState.AlliedWin;
            default:
                return MatchState.InProgress;
        }
    }

    // When the clock runs out, more tickets wins; level tickets is a draw.
    public static MatchState ResultForTimeLimit(int alliedTickets, int centralTickets)
    {
        if (alliedTickets > centralTickets)
        {
            return MatchState.AlliedWin;
        }

        if (centralTickets > alliedTickets)
        {
            return MatchState.CentralWin;
        }

        return MatchState.Draw;
    }

    // A draw scores nothing for either side.
    public static void AddRoundWin(MatchState result, ref int alliedWins, ref int centralWins)
    {
        if (result == MatchState.AlliedWin)
        {
            alliedWins++;
        }
        else if (result == MatchState.CentralWin)
        {
            centralWins++;
        }
    }

    // Who has taken the match, or InProgress while nobody has reached
    // roundsToWin. Anything below 1 means every round decides the match.
    public static MatchState MatchWinner(int alliedWins, int centralWins, int roundsToWin)
    {
        int needed = Math.Max(1, roundsToWin);

        if (alliedWins >= needed)
        {
            return MatchState.AlliedWin;
        }

        if (centralWins >= needed)
        {
            return MatchState.CentralWin;
        }

        return MatchState.InProgress;
    }

    public static RoundPhase PhaseAfterRound(int alliedWins, int centralWins, int roundsToWin)
    {
        return MatchWinner(alliedWins, centralWins, roundsToWin) != MatchState.InProgress
            ? RoundPhase.MatchOver
            : RoundPhase.RoundOver;
    }

    // Whole seconds for a countdown display: 0.2s left still shows 1.
    public static int WholeSecondsLeft(float seconds)
    {
        return seconds <= 0f ? 0 : (int)Math.Ceiling(seconds);
    }

    // m:ss, e.g. 14:05 or 0:09. Negative values show 0:00.
    public static string FormatClock(int totalSeconds)
    {
        int clamped = Math.Max(0, totalSeconds);
        return (clamped / 60) + ":" + (clamped % 60).ToString("00");
    }
}
