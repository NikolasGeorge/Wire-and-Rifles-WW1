using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class LookRulesTests
    {
        [Test]
        public void NotZoomedIsFullSpeed()
        {
            Assert.That(LookRules.ZoomScale(80f, 80f), Is.EqualTo(1f));
            Assert.That(LookRules.ZoomScale(90f, 80f), Is.EqualTo(1f));
        }

        [Test]
        public void UnknownFieldOfViewIsFullSpeed()
        {
            Assert.That(LookRules.ZoomScale(0f, 80f), Is.EqualTo(1f));
            Assert.That(LookRules.ZoomScale(30f, 0f), Is.EqualTo(1f));
        }

        [Test]
        public void ScopeSlowsLookByItsMagnification()
        {
            // 3 degrees against 80: tan(1.5) / tan(40) = about 1/32.
            Assert.That(LookRules.ZoomScale(3f, 80f), Is.InRange(0.030f, 0.033f));
        }

        [Test]
        public void MildZoomSlowsLookALittle()
        {
            // Shotgun: 70 against 80.
            Assert.That(LookRules.ZoomScale(70f, 80f), Is.InRange(0.83f, 0.84f));
        }

        [Test]
        public void MoreZoomIsNeverFaster()
        {
            float previous = 1f;

            for (float fov = 79f; fov >= 1f; fov -= 1f)
            {
                float scale = LookRules.ZoomScale(fov, 80f);
                Assert.That(scale, Is.LessThanOrEqualTo(previous));
                previous = scale;
            }
        }

        [Test]
        public void AimSensitivityOnlyAppliesWhenZoomed()
        {
            Assert.That(LookRules.LookScale(80f, 80f, 0.5f), Is.EqualTo(1f));
            Assert.That(LookRules.LookScale(40f, 80f, 2f), Is.EqualTo(2f * LookRules.ZoomScale(40f, 80f)).Within(0.0001f));
        }
    }
}
