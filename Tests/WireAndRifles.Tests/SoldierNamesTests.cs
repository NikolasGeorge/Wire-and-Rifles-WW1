using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class SoldierNamesTests
    {
        [Test]
        public void TheSameSeedIsTheSameManEverywhere()
        {
            Soldier a = SoldierNames.Get(Team.AlliedPowers, PlayerClass.Assault, 1234);
            Soldier b = SoldierNames.Get(Team.AlliedPowers, PlayerClass.Assault, 1234);
            Assert.That(a.FullLine, Is.EqualTo(b.FullLine));
        }

        [Test]
        public void ManyMenFewDoublesAndMostlyYoung()
        {
            var men = Enumerable.Range(0, 500).Select(seed => SoldierNames.Get(Team.CentralPowers, PlayerClass.Assault, seed)).ToList();
            Assert.That(new HashSet<string>(men.Select(man => man.FullLine)).Count, Is.GreaterThan(470));
            Assert.That(men.Min(man => man.Age), Is.EqualTo(18));
            Assert.That(men.Max(man => man.Age), Is.LessThan(40));
            Assert.That(men.Average(man => man.Age), Is.LessThan(26.0));
        }

        [Test]
        public void AnySeedMakesAWholeMan()
        {
            foreach (int seed in new[] { 0, -1, int.MinValue, int.MaxValue, 340573321 })
            {
                foreach (Team team in new[] { Team.AlliedPowers, Team.CentralPowers, Team.Neutral })
                {
                    Soldier man = SoldierNames.Get(team, PlayerClass.Officer, seed);
                    Assert.That(man.FullLine, Does.Match(@"^\S.* \S+ \S+, \d\d$"));
                    Assert.That(man.ShortLine.Length, Is.LessThanOrEqualTo(man.FullLine.Length));
                }
            }
        }

        private static string Did(int variation, int kills, int revives, int captures)
        {
            return SoldierNames.Epitaph(variation, 130f, kills, revives, captures);
        }

        private static string Lasted(int variation, float seconds) => SoldierNames.Epitaph(variation, seconds, 0, 0, 0);
        [Test]
        public void EveryWordingGivesTheRealNumber()
        {
            for (int v = 0; v < 24; v++)
            {
                Assert.That(Did(v, 0, 2, 0), Does.Contain("two").IgnoreCase.Or.Contain("twice"), "revives");
                Assert.That(Did(v, 5, 0, 0), Does.Contain("five").IgnoreCase, "kills");
                Assert.That(Did(v, 0, 0, 3), Does.Contain("three").IgnoreCase, "captures");
                Assert.That(Lasted(v, 250f), Does.Contain("four minutes").IgnoreCase);
                Assert.That(Did(v, 27, 0, 0), Does.Contain("27"));
            }
        }

        [Test]
        public void OnlyHisHighestStatIsTold()
        {
            for (int v = 0; v < 24; v++)
            {
                Assert.That(Did(v, 5, 2, 1), Is.EqualTo(Did(v, 5, 0, 0)), "kills highest");
                Assert.That(Did(v, 2, 4, 1), Is.EqualTo(Did(v, 0, 4, 0)), "revives highest");
                Assert.That(Did(v, 1, 0, 3), Is.EqualTo(Did(v, 0, 0, 3)), "captures highest");

                // Level: the rarer deed.
                Assert.That(Did(v, 2, 2, 2), Is.EqualTo(Did(v, 0, 2, 0)));
                Assert.That(Did(v, 2, 0, 2), Is.EqualTo(Did(v, 0, 0, 2)));
            }
        }
        [Test]
        public void TheNextLifeIsToldInOtherWords()
        {
            for (int v = -3; v < 60; v++)
            {
                Assert.That(Did(v, 0, 1, 0), Is.Not.EqualTo(Did(v + 1, 0, 1, 0)));
                Assert.That(Did(v, 0, 2, 0), Is.Not.EqualTo(Did(v + 1, 0, 2, 0)));
                Assert.That(Did(v, 3, 0, 0), Is.Not.EqualTo(Did(v + 1, 3, 0, 0)));
                Assert.That(Did(v, 0, 0, 1), Is.Not.EqualTo(Did(v + 1, 0, 0, 1)));
                Assert.That(Lasted(v, 20f), Is.Not.EqualTo(Lasted(v + 1, 20f)));
            }

            foreach ((int kills, int revives, int captures) in new[] { (1, 0, 0), (4, 0, 0), (0, 1, 0), (0, 4, 0), (0, 0, 1), (0, 0, 4), (0, 0, 0) })
            {
                int wordings = Enumerable.Range(0, 60).Select(v => Did(v, kills, revives, captures)).Distinct().Count();
                Assert.That(wordings, Is.GreaterThanOrEqualTo(7), kills + " kills, " + revives + " revives, " + captures + " captures");
            }
        }

        [Test]
        public void EveryLineIsASentence()
        {
            foreach (int n in new[] { 1, 2, 12, 40 })
            {
                for (int v = 0; v < 24; v++)
                {
                    foreach (string line in new[] { Did(v, n, 0, 0), Did(v, 0, n, 0), Did(v, 0, 0, n), Did(v, n, n, n), Lasted(v, n * 60f), Lasted(v, 5f) })
                    {
                        Assert.That(line, Does.Match(@"^[A-Z0-9].*\.$"));
                        Assert.That(line.Length, Is.LessThanOrEqualTo(36), "a glance: " + line);
                        Assert.That(line, Does.Not.Contain("{").And.Not.Contain("one men").And.Not.Contain("one minutes"));
                    }
                }
            }
        }
    }
}
