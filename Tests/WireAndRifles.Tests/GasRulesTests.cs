using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class GasRulesTests
    {
        [Test]
        public void ItBuildsHangsAndThins()
        {
            Assert.That(GasRules.Thickness(-1f, 0f), Is.Zero, "not before the first shell");
            Assert.That(GasRules.Thickness(1f, 0f), Is.InRange(0.05f, 0.2f));
            Assert.That(GasRules.Thickness(GasRules.BuildSeconds + 1f, 0f), Is.EqualTo(1f));
            Assert.That(GasRules.Thickness(GasRules.BuildSeconds + GasRules.HoldSeconds - 1f, 0f), Is.EqualTo(1f));
            Assert.That(GasRules.Thickness(GasRules.Seconds - 1f, 0f), Is.InRange(0.05f, 0.2f));
            Assert.That(GasRules.Thickness(GasRules.Seconds, 0f), Is.Zero);
        }

        [Test]
        public void ItThinsPastTheEdge()
        {
            float middle = GasRules.BuildSeconds + 5f;
            Assert.That(GasRules.Thickness(middle, GasRules.EdgeMetres * 0.5f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(GasRules.Thickness(middle, GasRules.EdgeMetres), Is.Zero);
        }

        [Test]
        public void AMaskStopsItAndThereIsTimeToPutItOn()
        {
            Assert.That(GasRules.Damage(1f, true, 60f), Is.Zero);
            Assert.That(GasRules.Damage(1f, false, 20f), Is.GreaterThan(100f), "nobody sits it out");

            // Two seconds to see it, and the mask: a scratch.
            float lost = 0f;

            for (float t = 0f; t < 2f + GasRules.MaskSeconds; t += GasRules.TickSeconds)
            {
                lost += GasRules.Damage(GasRules.Thickness(t, 0f), false, GasRules.TickSeconds);
            }

            Assert.That(lost, Is.LessThan(10f));
        }

        [Test]
        public void SmokeShellsMakeABiggerCloudThanGrenades()
        {
            Assert.That(SmokeRules.RadiusAt(5f), Is.EqualTo(SmokeRules.Radius).Within(0.001f));
            Assert.That(SmokeRules.RadiusAt(5f, SmokeRules.Shell), Is.EqualTo(9f).Within(0.001f));
            Assert.That(SmokeRules.RadiusAt(20f, SmokeRules.Shell), Is.EqualTo(9f).Within(0.001f));
            Assert.That(SmokeRules.RadiusAt(SmokeRules.Shell.Seconds, SmokeRules.Shell), Is.Zero);
        }
    }
}
