using System;
using System.Collections.Generic;

// Scoreboard data and rules with no Unity or Fish-Net dependency, so the test
// project compiles this file directly. TeamTicketManager.Scores.cs keeps the
// live table and syncs it.

// One row of the scoreboard. Synced to every client, keyed by connection id.
public struct PlayerScore
{
    public int ClientId;
    public string Name;
    public Team Team;
    public int Kills;
    public int Deaths;
    public int Revives;
    public int Captures;
    public int Ping;      // round trip in ms, reported by the client
    public bool IsHost;   // plays on the server, so has no ping
}

// What the server knows about one death. KillerClientId is -1 when no
// player is to blame (bleedout with nobody credited, barbed wire, a fall).
public struct KillReport
{
    public int VictimClientId;
    public string VictimName;
    public Team VictimTeam;
    public int KillerClientId;
    public string KillerName;
    public Team KillerTeam;
    public string Method;
}

public static class ScoreRules
{
    public static bool HasKiller(KillReport report)
    {
        return report.KillerClientId >= 0 && report.KillerClientId != report.VictimClientId;
    }

    public static bool IsSuicide(KillReport report)
    {
        return report.KillerClientId >= 0 && report.KillerClientId == report.VictimClientId;
    }

    // Only killing an enemy scores. Teamkills and suicides still cost the
    // victim a death, but give nobody a kill.
    public static bool CountsAsKill(KillReport report)
    {
        return HasKiller(report)
            && report.KillerTeam != Team.Neutral
            && report.KillerTeam != report.VictimTeam;
    }

    public static bool IsTeamKill(KillReport report)
    {
        return HasKiller(report)
            && report.KillerTeam != Team.Neutral
            && report.KillerTeam == report.VictimTeam;
    }

    // Applies a death to the table: the victim's death, and the killer's kill
    // when it counts. Unknown ids are ignored.
    public static void ApplyDeath(IDictionary<int, PlayerScore> table, KillReport report)
    {
        if (table.TryGetValue(report.VictimClientId, out PlayerScore victim))
        {
            victim.Deaths++;
            table[report.VictimClientId] = victim;
        }

        if (CountsAsKill(report) && table.TryGetValue(report.KillerClientId, out PlayerScore killer))
        {
            killer.Kills++;
            table[report.KillerClientId] = killer;
        }
    }

    // One team's rows, best first: kills, then fewest deaths, then revives,
    // then captures, then name so the order never flickers between equals.
    public static List<PlayerScore> SortedTeam(IEnumerable<PlayerScore> scores, Team team)
    {
        List<PlayerScore> rows = new List<PlayerScore>();

        foreach (PlayerScore score in scores)
        {
            if (score.Team == team)
            {
                rows.Add(score);
            }
        }

        rows.Sort((a, b) =>
        {
            int order = b.Kills.CompareTo(a.Kills);

            if (order == 0)
            {
                order = a.Deaths.CompareTo(b.Deaths);
            }

            if (order == 0)
            {
                order = b.Revives.CompareTo(a.Revives);
            }

            if (order == 0)
            {
                order = b.Captures.CompareTo(a.Captures);
            }

            if (order == 0)
            {
                order = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            }

            return order;
        });

        return rows;
    }

    // Same rows with every stat zeroed: a new round keeps who is on which
    // team but starts the numbers again.
    public static PlayerScore Cleared(PlayerScore score)
    {
        return new PlayerScore
        {
            ClientId = score.ClientId,
            Name = score.Name,
            Team = score.Team,
            Ping = score.Ping,
            IsHost = score.IsHost
        };
    }
}
