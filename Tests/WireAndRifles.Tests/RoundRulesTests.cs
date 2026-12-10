using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// The round cycle decides when tickets count, who can spawn, and when a
    /// match is over. A mistake here does not crash anything: it quietly
    /// lets players spawn early, costs tickets in warmup, or never ends the
    /// match, and only shows up mid-playtest.
    /// </summary>
    public class RoundRulesTests
    {
        [Test]
        public void OnlyALiveRoundCostsTickets()
        {
            Assert.Multiple(() =>
            {
                Assert.That(RoundRules.CountsTickets(RoundPhase.Live), Is.True);
                Assert.That(RoundRules.CountsTickets(RoundPhase.Warmup), Is.False);
                Assert.That(RoundRules.CountsTickets(RoundPhase.PreRound), Is.False);
                Assert.That(RoundRules.CountsTickets(RoundPhase.RoundOver), Is.False);
                Assert.That(RoundRules.CountsTickets(RoundPhase.MatchOver), Is.False);
            });
        }

        [Test]
        public void PreRoundHoldsEveryoneOnTheDeployScreen()
        {
            Assert.Multiple(() =>
            {
                Assert.That(RoundRules.AllowsSpawn(RoundPhase.PreRound), Is.False);
                Assert.That(RoundRules.AllowsCapture(RoundPhase.PreRound), Is.False);
            });
        }

        [Test]
        public void WarmupIsFreePlay()
        {
            Assert.Multiple(() =>
            {
                Assert.That(RoundRules.AllowsSpawn(RoundPhase.Warmup), Is.True);
                Assert.That(RoundRules.AllowsCapture(RoundPhase.Warmup), Is.True);
            });
        }

        [Test]
        public void NothingSpawnsOrCapturesOnceTheRoundIsDecided()
        {
            foreach (var phase in new[] { RoundPhase.RoundOver, RoundPhase.MatchOver })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(RoundRules.IsRoundDecided(phase), Is.True);
                    Assert.That(RoundRules.AllowsSpawn(phase), Is.False);
                    Assert.That(RoundRules.AllowsCapture(phase), Is.False);
                });
            }
        }

        [Test]
        public void DefaultPhaseIsLiveSoOfflinePlayIsUnchanged()
        {
            Assert.That(default(RoundPhase), Is.EqualTo(RoundPhase.Live));
        }

        [TestCase(0, 2, false)]
        [TestCase(1, 2, false)]
        [TestCase(2, 2, true)]
        [TestCase(5, 2, true)]
        [TestCase(1, 1, true)]
        [TestCase(1, 0, true)]   // 0 or less still needs the host
        [TestCase(0, 0, false)]
        public void WarmupEndsAtTheMinimumPlayerCount(int players, int minimum, bool expected)
        {
            Assert.That(RoundRules.HasEnoughPlayers(players, minimum), Is.EqualTo(expected));
        }

        [Test]
        public void RunningOutOfTicketsLosesTheRound()
        {
            Assert.Multiple(() =>
            {
                Assert.That(RoundRules.ResultForTicketLoss(Team.AlliedPowers), Is.EqualTo(MatchState.CentralWin));
                Assert.That(RoundRules.ResultForTicketLoss(Team.CentralPowers), Is.EqualTo(MatchState.AlliedWin));
                Assert.That(RoundRules.ResultForTicketLoss(Team.Neutral), Is.EqualTo(MatchState.InProgress));
            });
        }

        [TestCase(50, 30, MatchState.AlliedWin)]
        [TestCase(10, 11, MatchState.CentralWin)]
        [TestCase(40, 40, MatchState.Draw)]
        [TestCase(0, 0, MatchState.Draw)]
        public void TimeLimitGoesToTheTeamWithMoreTickets(int allied, int central, MatchState expected)
        {
            Assert.That(RoundRules.ResultForTimeLimit(allied, central), Is.EqualTo(expected));
        }

        [Test]
        public void ADrawScoresNothing()
        {
            int allied = 1, central = 1;

            RoundRules.AddRoundWin(MatchState.Draw, ref allied, ref central);

            Assert.That((allied, central), Is.EqualTo((1, 1)));
        }

        [Test]
        public void BestOfThreeEndsAtTwoWins()
        {
            int allied = 0, central = 0;

            RoundRules.AddRoundWin(MatchState.AlliedWin, ref allied, ref central);
            Assert.That(RoundRules.PhaseAfterRound(allied, central, 2), Is.EqualTo(RoundPhase.RoundOver));

            RoundRules.AddRoundWin(MatchState.CentralWin, ref allied, ref central);
            Assert.That(RoundRules.PhaseAfterRound(allied, central, 2), Is.EqualTo(RoundPhase.RoundOver));

            RoundRules.AddRoundWin(MatchState.CentralWin, ref allied, ref central);
            Assert.Multiple(() =>
            {
                Assert.That(RoundRules.PhaseAfterRound(allied, central, 2), Is.EqualTo(RoundPhase.MatchOver));
                Assert.That(RoundRules.MatchWinner(allied, central, 2), Is.EqualTo(MatchState.CentralWin));
            });
        }

        [TestCase(1)]
        [TestCase(0)]
        [TestCase(-3)]
        public void SingleRoundMatchesEndAfterEveryDecisiveRound(int roundsToWin)
        {
            Assert.Multiple(() =>
            {
                Assert.That(RoundRules.PhaseAfterRound(1, 0, roundsToWin), Is.EqualTo(RoundPhase.MatchOver));
                Assert.That(RoundRules.PhaseAfterRound(0, 0, roundsToWin), Is.EqualTo(RoundPhase.RoundOver));
            });
        }

        [TestCase(0f, 0)]
        [TestCase(-2f, 0)]
        [TestCase(0.2f, 1)]
        [TestCase(9.0f, 9)]
        [TestCase(9.01f, 10)]
        public void CountdownsRoundUpToWholeSeconds(float seconds, int expected)
        {
            Assert.That(RoundRules.WholeSecondsLeft(seconds), Is.EqualTo(expected));
        }

        [TestCase(900, "15:00")]
        [TestCase(845, "14:05")]
        [TestCase(9, "0:09")]
        [TestCase(0, "0:00")]
        [TestCase(-5, "0:00")]
        public void ClockFormatsAsMinutesAndSeconds(int seconds, string expected)
        {
            Assert.That(RoundRules.FormatClock(seconds), Is.EqualTo(expected));
        }
    }
}
