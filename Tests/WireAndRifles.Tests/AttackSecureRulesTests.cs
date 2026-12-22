using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class AttackSecureRulesTests
    {
        [TestCase(Team.AlliedPowers, 1, true, Team.AlliedPowers)]
        [TestCase(Team.AlliedPowers, 2, true, Team.CentralPowers)]
        [TestCase(Team.AlliedPowers, 3, true, Team.AlliedPowers)]
        [TestCase(Team.CentralPowers, 2, true, Team.AlliedPowers)]
        [TestCase(Team.AlliedPowers, 2, false, Team.AlliedPowers)]
        [TestCase(Team.Neutral, 1, true, Team.AlliedPowers)]
        [TestCase(Team.AlliedPowers, 0, true, Team.AlliedPowers)]
        public void AttackersSwapEachRound(Team first, int round, bool swap, Team expected)
        {
            Assert.That(AttackSecureRules.AttackerForRound(first, round, swap), Is.EqualTo(expected));
        }

        [Test]
        public void AutomaticSectorsFollowDistanceFromTheAttackers()
        {
            // A is 10 m from the attacking base, B 40 m, C 25 m.
            int[] sectors = AttackSecureRules.AssignSectors(new[] { 10f, 40f, 25f }, new[] { 0, 0, 0 }, Team.AlliedPowers);

            Assert.That(sectors, Is.EqualTo(new[] { 0, 2, 1 }));
            Assert.That(AttackSecureRules.SectorCount(sectors), Is.EqualTo(3));
        }

        [Test]
        public void EqualDistancesKeepListOrder()
        {
            int[] sectors = AttackSecureRules.AssignSectors(new[] { 5f, 5f }, null, Team.CentralPowers);

            Assert.That(sectors, Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void ManualSectorsGroupObjectives()
        {
            // Counted from the Allied base: A and B are sector 1, C is sector 2.
            int[] manual = { 1, 1, 2 };

            Assert.That(AttackSecureRules.AssignSectors(new[] { 0f, 0f, 0f }, manual, Team.AlliedPowers),
                Is.EqualTo(new[] { 0, 0, 1 }));
            Assert.That(AttackSecureRules.AssignSectors(new[] { 0f, 0f, 0f }, manual, Team.CentralPowers),
                Is.EqualTo(new[] { 1, 1, 0 }));
        }

        [Test]
        public void ManualNumbersMayHaveGaps()
        {
            int[] sectors = AttackSecureRules.AssignSectors(new[] { 0f, 0f, 0f }, new[] { 5, 10, 5 }, Team.AlliedPowers);

            Assert.That(sectors, Is.EqualTo(new[] { 0, 1, 0 }));
            Assert.That(AttackSecureRules.SectorCount(sectors), Is.EqualTo(2));
        }

        [Test]
        public void OneUnnumberedObjectiveMeansAutomatic()
        {
            int[] sectors = AttackSecureRules.AssignSectors(new[] { 30f, 20f, 10f }, new[] { 1, 0, 2 }, Team.AlliedPowers);

            Assert.That(sectors, Is.EqualTo(new[] { 2, 1, 0 }));
        }

        [Test]
        public void NoObjectivesMeansNoSectors()
        {
            Assert.That(AttackSecureRules.AssignSectors(new float[0], new int[0], Team.AlliedPowers), Is.Empty);
            Assert.That(AttackSecureRules.SectorCount(new int[0]), Is.EqualTo(0));
            Assert.That(AttackSecureRules.SectorCount(null), Is.EqualTo(0));
        }

        [TestCase(0, 1, SectorRole.Captured)]
        [TestCase(1, 1, SectorRole.Active)]
        [TestCase(2, 1, SectorRole.Locked)]
        public void RoleDependsOnTheFront(int sector, int active, SectorRole expected)
        {
            Assert.That(AttackSecureRules.RoleOf(sector, active), Is.EqualTo(expected));
        }

        [Test]
        public void SectorFallsOnlyWhenEveryPointIsHeld()
        {
            int[] sectors = { 0, 0, 1 };
            Team a = Team.AlliedPowers;
            Team c = Team.CentralPowers;

            Assert.That(AttackSecureRules.IsSectorTaken(sectors, new[] { a, c, c }, 0, a), Is.False);
            Assert.That(AttackSecureRules.IsSectorTaken(sectors, new[] { a, Team.Neutral, c }, 0, a), Is.False);
            Assert.That(AttackSecureRules.IsSectorTaken(sectors, new[] { a, a, c }, 0, a), Is.True);
            Assert.That(AttackSecureRules.IsSectorTaken(sectors, new[] { a, a, c }, 1, a), Is.False);
        }

        [Test]
        public void EmptyOrMismatchedSectorIsNeverTaken()
        {
            Assert.That(AttackSecureRules.IsSectorTaken(new[] { 0 }, new[] { Team.AlliedPowers }, 3, Team.AlliedPowers), Is.False);
            Assert.That(AttackSecureRules.IsSectorTaken(new[] { 0, 0 }, new[] { Team.AlliedPowers }, 0, Team.AlliedPowers), Is.False);
            Assert.That(AttackSecureRules.IsSectorTaken(null, null, 0, Team.AlliedPowers), Is.False);
        }

        [Test]
        public void PressingNeedsAnAttackerOnAPointNotYetFullyHeld()
        {
            Team a = Team.AlliedPowers;

            Assert.That(AttackSecureRules.IsPressing(0, Team.CentralPowers, true, a), Is.False);
            Assert.That(AttackSecureRules.IsPressing(1, Team.CentralPowers, true, a), Is.True);
            Assert.That(AttackSecureRules.IsPressing(1, Team.Neutral, false, a), Is.True);
            Assert.That(AttackSecureRules.IsPressing(2, a, false, a), Is.True);
            Assert.That(AttackSecureRules.IsPressing(2, a, true, a), Is.False);
        }

        [Test]
        public void ClockOutcome()
        {
            Assert.That(AttackSecureRules.TimerOutcome(false, false), Is.EqualTo(AttackTimerOutcome.Running));
            Assert.That(AttackSecureRules.TimerOutcome(false, true), Is.EqualTo(AttackTimerOutcome.Running));
            Assert.That(AttackSecureRules.TimerOutcome(true, true), Is.EqualTo(AttackTimerOutcome.Overtime));
            Assert.That(AttackSecureRules.TimerOutcome(true, false), Is.EqualTo(AttackTimerOutcome.DefendersWin));
        }

        [Test]
        public void OnlyAttackersPayTicketsInAttackAndSecure()
        {
            Team a = Team.AlliedPowers;
            Team c = Team.CentralPowers;

            Assert.That(AttackSecureRules.PaysTickets(GameMode.AttackAndSecure, a, a), Is.True);
            Assert.That(AttackSecureRules.PaysTickets(GameMode.AttackAndSecure, c, a), Is.False);
            Assert.That(AttackSecureRules.PaysTickets(GameMode.Conquest, c, a), Is.True);
            Assert.That(AttackSecureRules.UsesObjectiveBleed(GameMode.Conquest), Is.True);
            Assert.That(AttackSecureRules.UsesObjectiveBleed(GameMode.AttackAndSecure), Is.False);
        }

        [Test]
        public void WinForTeam()
        {
            Assert.That(AttackSecureRules.WinFor(Team.AlliedPowers), Is.EqualTo(MatchState.AlliedWin));
            Assert.That(AttackSecureRules.WinFor(Team.CentralPowers), Is.EqualTo(MatchState.CentralWin));
            Assert.That(AttackSecureRules.OtherTeam(Team.AlliedPowers), Is.EqualTo(Team.CentralPowers));
            Assert.That(AttackSecureRules.OtherTeam(Team.Neutral), Is.EqualTo(Team.Neutral));
        }

        [TestCase("conquest", true, GameMode.Conquest)]
        [TestCase("Attack", true, GameMode.AttackAndSecure)]
        [TestCase("attack-and-secure", true, GameMode.AttackAndSecure)]
        [TestCase(" AS ", true, GameMode.AttackAndSecure)]
        [TestCase("front", true, GameMode.FrontLine)]
        [TestCase("Front-Line", true, GameMode.FrontLine)]
        [TestCase("rush", false, GameMode.Conquest)]
        [TestCase("", false, GameMode.Conquest)]
        [TestCase(null, false, GameMode.Conquest)]
        public void ParsesModeNames(string text, bool ok, GameMode expected)
        {
            Assert.That(AttackSecureRules.TryParse(text, out GameMode mode), Is.EqualTo(ok));
            Assert.That(mode, Is.EqualTo(expected));
        }
    }
}
