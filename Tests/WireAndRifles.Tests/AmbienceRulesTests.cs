using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class AmbienceRulesTests
    {
        [Test]
        public void DistantGlowsFadeButNeverVanish()
        {
            Assert.That(AmbienceRules.DistantStrength(50f, 120f, 0.15f), Is.EqualTo(1f));
            Assert.That(AmbienceRules.DistantStrength(240f, 120f, 0.15f), Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(AmbienceRules.DistantStrength(100000f, 120f, 0.15f), Is.EqualTo(0.15f));
            Assert.That(AmbienceRules.DistantStrength(300f, 120f, 0.15f), Is.LessThan(AmbienceRules.DistantStrength(200f, 120f, 0.15f)));
        }

        [Test]
        public void DistantGunsAreNeverInsideTheMap()
        {
            for (int p = 0; p <= 10; p++)
            {
                for (int a = 0; a <= 20; a++)
                {
                    for (int b = 0; b <= 10; b++)
                    {
                        (float x, float z, _) = AmbienceRules.HorizonPoint(p / 10.01f, a / 20.01f, b / 10.01f);
                        Assert.That(AmbienceRules.InsidePlayArea(x, z), Is.False, $"({x}, {z})");
                    }
                }
            }
        }

        [Test]
        public void MostDistantGunsAreAlongTheFront()
        {
            (float x, float z, bool front) = AmbienceRules.HorizonPoint(0.1f, 0.2f, 0.5f);
            Assert.That(front, Is.True);
            Assert.That(z, Is.EqualTo(0f).Within(0.001f));
            Assert.That(x, Is.LessThan(AmbienceRules.MapCentreX - AmbienceRules.PlayHalfWidth));

            (_, float zBehind, bool frontBehind) = AmbienceRules.HorizonPoint(0.9f, 0.7f, 0.5f);
            Assert.That(frontBehind, Is.False);
            Assert.That(zBehind, Is.GreaterThan(AmbienceRules.PlayHalfLength));
        }
    }
}
