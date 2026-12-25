using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class OctopusRulesTests
    {
        [Test]
        public void HeBlendsInOnlyWhileHeKeepsStill()
        {
            Assert.That(OctopusRules.Goal(0f, 99f, true), Is.EqualTo(1f));
            Assert.That(OctopusRules.Goal(1.6f, 99f, true), Is.InRange(0.3f, 0.7f), "creeping crouched");
            Assert.That(OctopusRules.Goal(3.15f, 99f, true), Is.Zero, "walking");
            Assert.That(OctopusRules.Goal(0f, 0.5f, true), Is.Zero, "his own fire gives him away");
            Assert.That(OctopusRules.Goal(0f, 99f, false), Is.Zero, "nor when he is dead");
        }

        [Test]
        public void ItComesSlowlyAndIsGoneAtOnce()
        {
            float now = 0f, there = 0f, gone = 0f;
            for (; now < 1f; there += 0.02f) now = OctopusRules.Step(now, 1f, 0.02f);
            for (; now > 0f; gone += 0.02f) now = OctopusRules.Step(now, 0f, 0.02f);
            Assert.That(there, Is.EqualTo(OctopusRules.SecondsIn).Within(0.05f));
            Assert.That(gone, Is.EqualTo(OctopusRules.SecondsOut).Within(0.05f));
            Assert.That(OctopusRules.Step(0.5f, 0.5f, 0.1f), Is.EqualTo(0.5f));
        }
    }
}
