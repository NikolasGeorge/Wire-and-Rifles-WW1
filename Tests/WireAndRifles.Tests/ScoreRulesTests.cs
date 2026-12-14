using System.Collections.Generic;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class ScoreRulesTests
    {
        private const int Alex = 1;
        private const int Sam = 2;
        private const int Kim = 3;

        private static Dictionary<int, PlayerScore> Table()
        {
            return new Dictionary<int, PlayerScore>
            {
                [Alex] = new PlayerScore { ClientId = Alex, Name = "Alex", Team = Team.AlliedPowers },
                [Sam] = new PlayerScore { ClientId = Sam, Name = "Sam", Team = Team.CentralPowers },
                [Kim] = new PlayerScore { ClientId = Kim, Name = "Kim", Team = Team.AlliedPowers }
            };
        }

        private static KillReport Kill(int killer, Team killerTeam, int victim, Team victimTeam)
        {
            return new KillReport
            {
                KillerClientId = killer,
                KillerTeam = killerTeam,
                VictimClientId = victim,
                VictimTeam = victimTeam
            };
        }

        [Test]
        public void EnemyKillScoresAKillAndADeath()
        {
            Dictionary<int, PlayerScore> table = Table();
            ScoreRules.ApplyDeath(table, Kill(Alex, Team.AlliedPowers, Sam, Team.CentralPowers));

            Assert.That(table[Alex].Kills, Is.EqualTo(1));
            Assert.That(table[Alex].Deaths, Is.EqualTo(0));
            Assert.That(table[Sam].Deaths, Is.EqualTo(1));
            Assert.That(table[Sam].Kills, Is.EqualTo(0));
        }

        [Test]
        public void TeamkillCostsADeathButScoresNoKill()
        {
            Dictionary<int, PlayerScore> table = Table();
            KillReport report = Kill(Alex, Team.AlliedPowers, Kim, Team.AlliedPowers);
            ScoreRules.ApplyDeath(table, report);

            Assert.That(ScoreRules.IsTeamKill(report), Is.True);
            Assert.That(table[Alex].Kills, Is.EqualTo(0));
            Assert.That(table[Kim].Deaths, Is.EqualTo(1));
        }

        [Test]
        public void SuicideCostsADeathButScoresNoKill()
        {
            Dictionary<int, PlayerScore> table = Table();
            KillReport report = Kill(Sam, Team.CentralPowers, Sam, Team.CentralPowers);
            ScoreRules.ApplyDeath(table, report);

            Assert.That(ScoreRules.IsSuicide(report), Is.True);
            Assert.That(ScoreRules.HasKiller(report), Is.False);
            Assert.That(ScoreRules.IsTeamKill(report), Is.False);
            Assert.That(table[Sam].Kills, Is.EqualTo(0));
            Assert.That(table[Sam].Deaths, Is.EqualTo(1));
        }

        [Test]
        public void DeathWithNoKillerOnlyCountsTheDeath()
        {
            Dictionary<int, PlayerScore> table = Table();
            ScoreRules.ApplyDeath(table, Kill(-1, Team.Neutral, Sam, Team.CentralPowers));

            Assert.That(table[Sam].Deaths, Is.EqualTo(1));
            Assert.That(table[Alex].Kills + table[Kim].Kills, Is.EqualTo(0));
        }

        [Test]
        public void KillerWhoAlreadyLeftIsIgnored()
        {
            Dictionary<int, PlayerScore> table = Table();
            ScoreRules.ApplyDeath(table, Kill(99, Team.AlliedPowers, Sam, Team.CentralPowers));

            Assert.That(table.ContainsKey(99), Is.False);
            Assert.That(table[Sam].Deaths, Is.EqualTo(1));
        }

        [Test]
        public void TeamsSortByKillsThenFewestDeathsThenName()
        {
            PlayerScore[] rows =
            {
                new PlayerScore { Name = "bea", Team = Team.AlliedPowers, Kills = 3, Deaths = 2 },
                new PlayerScore { Name = "Ann", Team = Team.AlliedPowers, Kills = 3, Deaths = 2 },
                new PlayerScore { Name = "Cal", Team = Team.AlliedPowers, Kills = 3, Deaths = 1 },
                new PlayerScore { Name = "Dee", Team = Team.AlliedPowers, Kills = 5, Deaths = 9 },
                new PlayerScore { Name = "Eve", Team = Team.CentralPowers, Kills = 9 },
                new PlayerScore { Name = "Fay", Team = Team.AlliedPowers, Kills = 3, Deaths = 2, Revives = 4 }
            };

            List<PlayerScore> allied = ScoreRules.SortedTeam(rows, Team.AlliedPowers);

            Assert.That(allied.ConvertAll(r => r.Name), Is.EqualTo(new[] { "Dee", "Cal", "Fay", "Ann", "bea" }));
        }

        [Test]
        public void ClearingKeepsWhoAndWhichTeam()
        {
            PlayerScore score = new PlayerScore
            {
                ClientId = 7, Name = "Alex", Team = Team.CentralPowers,
                Kills = 4, Deaths = 3, Revives = 2, Captures = 1, Ping = 85, IsHost = true
            };

            PlayerScore cleared = ScoreRules.Cleared(score);

            Assert.That(cleared.ClientId, Is.EqualTo(7));
            Assert.That(cleared.Name, Is.EqualTo("Alex"));
            Assert.That(cleared.Team, Is.EqualTo(Team.CentralPowers));
            Assert.That(cleared.Ping, Is.EqualTo(85));
            Assert.That(cleared.IsHost, Is.True);
            Assert.That(cleared.Kills + cleared.Deaths + cleared.Revives + cleared.Captures, Is.EqualTo(0));
        }
    }
}
