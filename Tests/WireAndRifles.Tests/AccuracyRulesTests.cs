using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class AccuracyRulesTests
    {
        [Test]
        public void StillThenCrouchedThenWalking()
        {
            Assert.That(AccuracyRules.MovingShare(false, false), Is.EqualTo(0f));
            Assert.That(AccuracyRules.MovingShare(false, true), Is.EqualTo(0f));
            Assert.That(AccuracyRules.MovingShare(true, true), Is.InRange(0.01f, 0.99f));
            Assert.That(AccuracyRules.MovingShare(true, false), Is.EqualTo(1f));
        }
    }
}
