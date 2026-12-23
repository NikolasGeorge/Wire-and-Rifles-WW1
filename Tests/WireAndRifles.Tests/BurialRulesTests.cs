using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BurialRulesTests
    {
        [Test]
        public void HeGoesDownInStepsWithPausesBetween()
        {
            float pause = BurialRules.StepSeconds - 0.1f;
            Assert.That(BurialRules.Depth(0f), Is.EqualTo(0f));
            Assert.That(BurialRules.Depth(BurialRules.MoveSeconds), Is.EqualTo(BurialRules.StepMetres).Within(0.001f));
            Assert.That(BurialRules.Depth(pause), Is.EqualTo(BurialRules.StepMetres).Within(0.001f), "still between two steps");
            Assert.That(BurialRules.Depth(BurialRules.StepSeconds + BurialRules.MoveSeconds), Is.EqualTo(2f * BurialRules.StepMetres).Within(0.001f));
            Assert.That(BurialRules.Depth(BurialRules.Seconds), Is.GreaterThan(0.6f), "all of him");
        }

        [Test]
        public void HeNeverComesUpAgain()
        {
            float before = 0f;

            for (float t = 0f; t < BurialRules.AllSeconds; t += 0.05f)
            {
                Assert.That(BurialRules.Depth(t), Is.GreaterThanOrEqualTo(before - 0.0001f));
                before = BurialRules.Depth(t);
            }
        }

        [Test]
        public void TheMudCoversHimThenSettles()
        {
            Assert.That(BurialRules.Mud(0f), Is.EqualTo(0f));
            Assert.That(BurialRules.Mud(BurialRules.Seconds - 0.1f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(BurialRules.Mud(BurialRules.AllSeconds), Is.EqualTo(0f));
            Assert.That(BurialRules.Step(-1f), Is.EqualTo(0));
            Assert.That(BurialRules.Step(0f), Is.EqualTo(1));
            Assert.That(BurialRules.Step(100f), Is.EqualTo(BurialRules.Steps));
        }
    }
}
