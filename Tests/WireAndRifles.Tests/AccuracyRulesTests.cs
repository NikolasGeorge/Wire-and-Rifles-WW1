using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class AccuracyRulesTests
    {
        [Test]
        public void StillThenCrouchedThenWalking()
        {
            Assert.That(AccuracyRules.MovingShare(false, false, false), Is.EqualTo(0f));
            Assert.That(AccuracyRules.MovingShare(false, true, false), Is.EqualTo(0f));
            Assert.That(AccuracyRules.MovingShare(true, true, false), Is.InRange(0.01f, 0.99f));
            Assert.That(AccuracyRules.MovingShare(true, false, false), Is.EqualTo(1f));
        }

        [Test]
        public void MaskedAndStillIsLikeWalking()
        {
            float still = AccuracyRules.MovingShare(false, false, true);
            Assert.That(still, Is.EqualTo(AccuracyRules.MovingShare(true, false, false)));
            Assert.That(AccuracyRules.MovingShare(true, true, true), Is.GreaterThan(still));
            Assert.That(AccuracyRules.MovingShare(true, false, true), Is.GreaterThan(AccuracyRules.MovingShare(true, true, true)));
        }

        [Test]
        public void RunningInTheMaskIsFarWorseThanStandingInIt()
        {
            Assert.That(AccuracyRules.MovingShare(true, false, true), Is.GreaterThanOrEqualTo(2f * AccuracyRules.MovingShare(false, false, true)));
        }

        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(true, false)]
        public void TheMaskAlwaysCosts(bool moving, bool crouched)
        {
            Assert.That(AccuracyRules.MovingShare(moving, crouched, true), Is.GreaterThan(AccuracyRules.MovingShare(moving, crouched, false)));
        }
    }
}
