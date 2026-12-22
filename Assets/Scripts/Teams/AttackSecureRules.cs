using System;
using System.Collections.Generic;

// Attack and Secure rules with no Unity or Fish-Net dependency, so the test
// project compiles this file directly. TeamTicketManager.AttackSecure.cs
// drives the mode and replicates it; this file only decides.
//
// One team attacks, the other defends. The objectives are split into
// sectors in a line from the attackers' base to the defenders'. Only the
// current sector can be captured; the attackers take it by holding every
// objective in it, which locks those points to them and opens the next
// sector. The attackers win by taking the last sector. The defenders win when
// the sector clock runs out (unless attackers are still on a point: then the
// round goes to overtime until the point falls or is cleared) or when the
// attackers run out of tickets. Defenders have no ticket limit.

// Synced as a byte: the values are part of the network protocol.
public enum GameMode : byte
{
    Conquest = 0,
    AttackAndSecure = 1,
    FrontLine = 2 // FrontLineRules
}

// Where an objective stands relative to the front.
public enum SectorRole
{
    // Behind the front: taken by the attackers and locked to them.
    Captured,

    // The front: can be captured (and retaken by the defenders).
    Active,

    // Ahead of the front: held by the defenders and locked until reached.
    Locked
}

public enum AttackTimerOutcome
{
    Running,
    Overtime,
    DefendersWin
}

public static class AttackSecureRules
{
    public static Team OtherTeam(Team team)
    {
        switch (team)
        {
            case Team.AlliedPowers:
                return Team.CentralPowers;
            case Team.CentralPowers:
                return Team.AlliedPowers;
            default:
                return Team.Neutral;
        }
    }

    // Round 1 is attacked by firstAttacker; with swapping on, the sides
    // change every round so in a best-of-three both teams attack.
    public static Team AttackerForRound(Team firstAttacker, int roundNumber, bool swapEachRound)
    {
        if (firstAttacker != Team.AlliedPowers && firstAttacker != Team.CentralPowers)
        {
            firstAttacker = Team.AlliedPowers;
        }

        int round = Math.Max(1, roundNumber);

        return !swapEachRound || round % 2 == 1 ? firstAttacker : OtherTeam(firstAttacker);
    }

    // The sector (0 = the first one the attackers face) for each objective.
    //
    // distanceFromAttackers: how far each objective lies along the line from
    // the attacking base toward the defending one.
    // manualSectors: each objective's Inspector sector number, counted from
    // the Allied base (1 = nearest it); 0 means automatic. The numbers are
    // used only when every objective has one: objectives sharing a number
    // form one sector, and the order flips when the Central Powers attack.
    // Otherwise each objective is its own sector, nearest the attackers first.
    public static int[] AssignSectors(float[] distanceFromAttackers, int[] manualSectors, Team attacker)
    {
        int count = distanceFromAttackers != null ? distanceFromAttackers.Length : 0;
        int[] sectors = new int[count];

        if (count == 0)
        {
            return sectors;
        }

        if (AllManual(manualSectors, count))
        {
            SortedSet<int> distinct = new SortedSet<int>();

            for (int i = 0; i < count; i++)
            {
                distinct.Add(manualSectors[i]);
            }

            List<int> order = new List<int>(distinct);

            if (attacker == Team.CentralPowers)
            {
                order.Reverse();
            }

            for (int i = 0; i < count; i++)
            {
                sectors[i] = order.IndexOf(manualSectors[i]);
            }

            return sectors;
        }

        int[] byDistance = new int[count];

        for (int i = 0; i < count; i++)
        {
            byDistance[i] = i;
        }

        // Stable: equal distances keep their original (letter) order.
        Array.Sort(byDistance, (a, b) =>
        {
            int compare = distanceFromAttackers[a].CompareTo(distanceFromAttackers[b]);
            return compare != 0 ? compare : a.CompareTo(b);
        });

        for (int rank = 0; rank < count; rank++)
        {
            sectors[byDistance[rank]] = rank;
        }

        return sectors;
    }

    private static bool AllManual(int[] manualSectors, int count)
    {
        if (manualSectors == null || manualSectors.Length != count)
        {
            return false;
        }

        foreach (int sector in manualSectors)
        {
            if (sector <= 0)
            {
                return false;
            }
        }

        return true;
    }

    public static int SectorCount(int[] sectors)
    {
        int highest = -1;

        if (sectors != null)
        {
            foreach (int sector in sectors)
            {
                highest = Math.Max(highest, sector);
            }
        }

        return highest + 1;
    }

    public static SectorRole RoleOf(int sector, int activeSector)
    {
        if (sector < activeSector)
        {
            return SectorRole.Captured;
        }

        return sector == activeSector ? SectorRole.Active : SectorRole.Locked;
    }

    // A sector falls when the attackers hold every objective in it.
    public static bool IsSectorTaken(int[] sectors, Team[] owners, int sector, Team attacker)
    {
        if (sectors == null || owners == null || sectors.Length != owners.Length)
        {
            return false;
        }

        bool any = false;

        for (int i = 0; i < sectors.Length; i++)
        {
            if (sectors[i] != sector)
            {
                continue;
            }

            any = true;

            if (owners[i] != attacker)
            {
                return false;
            }
        }

        return any;
    }

    // Attackers are pressing a point when at least one of them who can
    // capture is standing on it and they do not already hold it fully.
    public static bool IsPressing(int attackersOnPoint, Team owner, bool fullyHeld, Team attacker)
    {
        return attackersOnPoint > 0 && !(owner == attacker && fullyHeld);
    }

    public static AttackTimerOutcome TimerOutcome(bool timeUp, bool attackersPressing)
    {
        if (!timeUp)
        {
            return AttackTimerOutcome.Running;
        }

        return attackersPressing ? AttackTimerOutcome.Overtime : AttackTimerOutcome.DefendersWin;
    }

    // Defenders have no ticket limit; everyone pays in Conquest.
    public static bool PaysTickets(GameMode mode, Team team, Team attacker)
    {
        return mode != GameMode.AttackAndSecure || team == attacker;
    }

    // Holding a majority bleeds the enemy only in Conquest; in Attack and
    // Secure the defenders start holding everything.
    public static bool UsesObjectiveBleed(GameMode mode)
    {
        return mode == GameMode.Conquest;
    }

    public static MatchState WinFor(Team team)
    {
        switch (team)
        {
            case Team.AlliedPowers:
                return MatchState.AlliedWin;
            case Team.CentralPowers:
                return MatchState.CentralWin;
            default:
                return MatchState.Draw;
        }
    }

    public static string DisplayName(GameMode mode)
    {
        switch (mode)
        {
            case GameMode.AttackAndSecure: return "Attack and Secure";
            case GameMode.FrontLine: return "Front Line";
            default: return "Conquest";
        }
    }

    // For the -mode launch option: frontline, front, fl, conquest, cq,
    // attack, attackandsecure, as.
    public static bool TryParse(string text, out GameMode mode)
    {
        mode = GameMode.Conquest;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string key = text.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");

        switch (key)
        {
            case "conquest":
            case "cq":
                mode = GameMode.Conquest;
                return true;

            case "attack":
            case "attackandsecure":
            case "attacksecure":
            case "as":
                mode = GameMode.AttackAndSecure;
                return true;

            case "frontline":
            case "front":
            case "fl":
                mode = GameMode.FrontLine;
                return true;

            default:
                return false;
        }
    }
}
