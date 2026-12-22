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
        public void BinocularsMagnifyAQuarterToThreeQuartersOfTheScope()
        {
            float scope = 1f / LookRules.ZoomScale(3f, 80f);

            foreach (float share in new[] { LookRules.BinocularMinShare, LookRules.BinocularMaxShare })
            {
                float fov = LookRules.FieldOfViewAtShare(3f, share);
                Assert.That(1f / LookRules.ZoomScale(fov, 80f), Is.EqualTo(scope * share).Within(0.01f));
            }

            float zoom = LookRules.BinocularMinShare;
            for (int i = 0; i < 20; i++) zoom = LookRules.StepBinocularShare(zoom, 120f);
            Assert.That(zoom, Is.EqualTo(0.75f), "the wheel stops at the top");
            Assert.That(LookRules.StepBinocularShare(zoom, 0f), Is.EqualTo(0.75f), "no wheel, no change");
            for (int i = 0; i < 20; i++) zoom = LookRules.StepBinocularShare(zoom, -1f);
            Assert.That(zoom, Is.EqualTo(0.25f), "and at the bottom");
        }

        [Test]
        public void AimSensitivityOnlyAppliesWhenZoomed()
        {
            Assert.That(LookRules.LookScale(80f, 80f, 0.5f), Is.EqualTo(1f));
            Assert.That(LookRules.LookScale(40f, 80f, 2f), Is.EqualTo(2f * LookRules.ZoomScale(40f, 80f)).Within(0.0001f));
        }
    }
}
