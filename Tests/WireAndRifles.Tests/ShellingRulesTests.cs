using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class ShellingRulesTests
    {
        [Test]
        public void EveryClientPlansTheSameShells()
        {
            Assert.That(ShellingRules.Plan(5, 30, 10f), Is.EqualTo(ShellingRules.Plan(5, 30, 10f)));
            Assert.That(ShellingRules.Plan(5, 30, 10f), Is.Not.EqualTo(ShellingRules.Plan(6, 30, 10f)));
        }

        [Test]
        public void BothSidesFireWithinTheTimeAndStopShortOfTheTrenches()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                ShellFall[] shells = ShellingRules.Plan(seed, 30, 10f);
                Assert.That(shells.Count(s => s.Allied), Is.EqualTo(30));
                Assert.That(shells.Count(s => !s.Allied), Is.EqualTo(30));
                Assert.That(shells.Select(s => s.Time), Is.Ordered);

                foreach (ShellFall shell in shells)
                {
                    Assert.That(shell.Time, Is.InRange(0f, 10f));
                    Assert.That(shell.Along, Is.InRange(0f, 1f));
                    Assert.That(shell.Across, Is.InRange(-1f, 1f));
                    Assert.That(shell.Kind, Is.InRange(0f, 1f));
                }
            }
        }

        [Test]
        public void EachCurtainCreepsTowardsTheEnemyAndTheyCrossInTheMiddle()
        {
            foreach (bool allied in new[] { true, false })
            {
                ShellFall[] own = ShellingRules.Plan(3, 30, 10f).Where(s => s.Allied == allied).ToArray();
                Assert.That(own.Take(5).Average(s => s.Along), Is.LessThan(0.15f));
                Assert.That(own.Where(s => s.Time > 4f && s.Time < 6f).Average(s => s.Along), Is.EqualTo(0.5f).Within(0.08f));
                Assert.That(own.Reverse().Take(5).Average(s => s.Along), Is.GreaterThan(0.85f));
            }
        }

        [Test]
        public void AShellIsFeltLessFurtherOff()
        {
            Assert.That(ShellingRules.Felt(5f, 14f, 90f), Is.EqualTo(1f));
            Assert.That(ShellingRules.Felt(52f, 14f, 90f), Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(ShellingRules.Felt(90f, 14f, 90f), Is.EqualTo(0f));
        }

        [Test]
        public void KindsComeUpByTheirWeight()
        {
            var weights = new[] { 5f, 0f, 3f, 2f };
            Assert.That(ShellingRules.Pick(0f, weights), Is.EqualTo(0));
            Assert.That(ShellingRules.Pick(0.49f, weights), Is.EqualTo(0));
            Assert.That(ShellingRules.Pick(0.51f, weights), Is.EqualTo(2));
            Assert.That(ShellingRules.Pick(0.81f, weights), Is.EqualTo(3));
            Assert.That(ShellingRules.Pick(1f, weights), Is.EqualTo(3));
            Assert.That(ShellingRules.Pick(1f, new[] { 1f, 0f }), Is.EqualTo(0), "never one that is switched off");
            Assert.That(ShellingRules.Pick(0.5f, new float[0]), Is.EqualTo(-1));
            Assert.That(ShellingRules.Pick(0.5f, new[] { 0f }), Is.EqualTo(-1));
        }

        [Test]
        public void NoShellsIsFine()
        {
            Assert.That(ShellingRules.Plan(1, 0, 10f), Is.Empty);
            Assert.That(ShellingRules.Plan(1, -3, 10f), Is.Empty);
        }
    }
}
