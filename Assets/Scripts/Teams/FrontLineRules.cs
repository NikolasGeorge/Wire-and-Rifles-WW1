using System;

// Front Line rules with no Unity or Fish-Net dependency, so the test project
// compiles this file directly. TeamTicketManager.FrontLine.cs drives the mode
// and replicates it; this file only decides.
//
// A round goes through stages:
//
//   Prepare       Two minutes. Every point is neutral; each side takes its own
//                 front trench, digs and builds. Nobody may go past his
//                 trench and the middle is locked.
//   Middle        The middle opens. Whoever takes it first goes on to
//   Hold          hold it for five minutes. Lose it and the other side has
//                 its own five minutes to hold.
//   Assault       Held: that side attacks the enemy's trench against the
//                 clock. Taken = round won. Not taken = they are back to
//                 holding the middle, which the other side now attacks, and
//                 so on until a trench falls or a side is out of tickets.

// Synced as a byte: the values are part of the network protocol.
public enum FrontStage : byte
{
    None = 0,
    Prepare = 1,
    Middle = 2,
    Hold = 3,
    Assault = 4
}

// What the points look like at this moment.
public struct FrontPoints
{
    // Who holds every middle point, Neutral if nobody does.
    public Team MiddleOwner;

    // The attackers hold the trench they are after (Assault).
    public bool TargetTaken;
}

public struct FrontStep
{
    public FrontStage Stage;

    // Who holds the middle (Hold) or attacks (Assault); else Neutral.
    public Team Team;

    // Not Neutral once the round is won.
    public Team Winner;

    // The clock is out but somebody is still fighting for the point.
    public bool Overtime;
}

public static class FrontLineRules
{
    // The point is on the clock only while its holder really has it.
    public static bool ClockRuns(FrontStage stage, Team team, Team middleOwner)
    {
        switch (stage)
        {
            case FrontStage.Prepare:
            case FrontStage.Assault:
                return true;
            case FrontStage.Hold:
                return middleOwner == team;
            default:
                return false;
        }
    }

    // enemyPressing: in Hold somebody of the other side is on the middle, in
    // Assault an attacker is on the trench he is after.
    public static FrontStep Next(FrontStage stage, Team team, FrontPoints points, bool timeUp, bool enemyPressing)
    {
        var step = new FrontStep { Stage = stage, Team = team, Winner = Team.Neutral };

        switch (stage)
        {
            case FrontStage.Prepare:
                // Always the full time. A trench nobody took is given to its side.
                if (timeUp)
                {
                    step.Stage = FrontStage.Middle;
                }

                break;

            case FrontStage.Middle:
                if (points.MiddleOwner != Team.Neutral)
                {
                    step.Stage = FrontStage.Hold;
                    step.Team = points.MiddleOwner;
                }

                break;

            case FrontStage.Hold:
                if (points.MiddleOwner != Team.Neutral && points.MiddleOwner != team)
                {
                    step.Team = points.MiddleOwner;
                }
                else if (timeUp && points.MiddleOwner == team)
                {
                    if (enemyPressing)
                    {
                        step.Overtime = true;
                    }
                    else
                    {
                        step.Stage = FrontStage.Assault;
                    }
                }

                break;

            case FrontStage.Assault:
                if (points.TargetTaken)
                {
                    step.Winner = team;
                }
                else if (timeUp)
                {
                    if (enemyPressing)
                    {
                        step.Overtime = true;
                    }
                    else
                    {
                        // Thrown back one point, not all the way to his own trench.
                        step.Stage = FrontStage.Hold;
                    }
                }

                break;
        }

        return step;
    }

    // Which part of the line each point is, from how far along the way from
    // the Allied base to the Central one it lies: the nearest is the Allied
    // trench, the farthest the Central one, everything between the middle
    // (Neutral). Null if there are not three points to make a line of.
    public static Team[] SidesOf(float[] distanceFromAllied)
    {
        if (distanceFromAllied == null || distanceFromAllied.Length < 3)
        {
            return null;
        }

        int nearest = 0;
        int farthest = 0;

        for (int i = 1; i < distanceFromAllied.Length; i++)
        {
            if (distanceFromAllied[i] < distanceFromAllied[nearest]) nearest = i;
            if (distanceFromAllied[i] >= distanceFromAllied[farthest]) farthest = i;
        }

        var sides = new Team[distanceFromAllied.Length];
        sides[nearest] = Team.AlliedPowers;
        sides[farthest] = Team.CentralPowers;
        return sides;
    }

    // How a point stands in a stage. side: whose trench it is (Neutral = the
    // middle). owner: who it is handed to; onlyTeam: the only side that can
    // take it (Neutral = both). keep: leave it just as it is, if it is open.
    public static void PointState(FrontStage stage, Team team, Team side, out Team owner, out bool locked, out Team onlyTeam, out bool keep)
    {
        onlyTeam = Team.Neutral;
        keep = false;

        if (side == Team.Neutral)
        {
            owner = stage == FrontStage.Hold || stage == FrontStage.Assault ? team : Team.Neutral;
            locked = stage != FrontStage.Middle && stage != FrontStage.Hold;
            keep = stage == FrontStage.Hold; // just taken by fighting
            return;
        }

        if (stage == FrontStage.Prepare)
        {
            owner = Team.Neutral;
            locked = false;
            onlyTeam = side;
            return;
        }

        owner = side;
        locked = !(stage == FrontStage.Assault && side != team);
    }

    // Metres a man is past the line he may not cross while both sides prepare
    // (negative = still behind it): aheadOfTrench metres in front of his own
    // trench, square to the way to the enemy's.
    public static float MetresPast(float x, float z, float trenchX, float trenchZ, float enemyX, float enemyZ, float aheadOfTrench)
    {
        float wayX = enemyX - trenchX;
        float wayZ = enemyZ - trenchZ;
        float length = (float)Math.Sqrt(wayX * wayX + wayZ * wayZ);

        if (length < 0.01f)
        {
            return float.NegativeInfinity;
        }

        return ((x - trenchX) * wayX + (z - trenchZ) * wayZ) / length - aheadOfTrench;
    }

    // What the local team has to do now, for the clock's sub line. point: the
    // letter the stage is about (the middle, or the trench under attack).
    // trenchTaken: the local team has its own trench.
    public static string Order(FrontStage stage, Team team, Team local, string point, bool trenchTaken)
    {
        bool mine = local != Team.Neutral && local == team;

        switch (stage)
        {
            case FrontStage.Prepare:
                return trenchTaken ? "DIG IN AND BUILD" : "TAKE YOUR TRENCH";
            case FrontStage.Middle:
                return "TAKE OBJECTIVE " + point;
            case FrontStage.Hold:
                return local == Team.Neutral ? SideName(team) + " HOLD " + point
                    : mine ? "HOLD OBJECTIVE " + point : "TAKE OBJECTIVE " + point;
            case FrontStage.Assault:
                return local == Team.Neutral ? SideName(team) + " ATTACK " + point
                    : mine ? "ATTACK OBJECTIVE " + point : "DEFEND OBJECTIVE " + point;
            default:
                return "";
        }
    }

    private static string SideName(Team team)
    {
        return team == Team.AlliedPowers ? "ALLIED POWERS" : team == Team.CentralPowers ? "CENTRAL POWERS" : "";
    }
}
