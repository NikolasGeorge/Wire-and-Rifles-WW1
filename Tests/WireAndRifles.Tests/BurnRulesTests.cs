using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BurnRulesTests
    {
        // What the ground fire does (10 a second), touched twice a second for so long.
        private static float Hurt(float inFlames, float after)
        {
            float hurt = 0f;
            for (float t = 0f; t < inFlames + after; t += 0.05f) hurt += BurnRules.DamagePerSecond(10f, t, t < inFlames ? 0f : t - inFlames + 0.81f) * 0.05f;
            return hurt;
        }

        [Test]
        public void StayingInItIsWhatKills()
        {
            Assert.That(Hurt(0f, 5f), Is.EqualTo(50f).Within(1.5f), "through it and out: as before");
            Assert.That(Hurt(3f, 0f), Is.InRange(50f, 60f));
            Assert.That(Hurt(5f, 0f), Is.GreaterThan(100f), "nobody stands in it for five seconds");
            Assert.That(BurnRules.DamagePerSecond(10f, 60f, 0f), Is.EqualTo(25f), "and no worse than that");
        }

        [Test]
        public void OutOfTheFlamesItIsTheUsualAgain()
        {
            Assert.That(BurnRules.InFlames(0.5f), Is.True, "it touches him twice a second");
            Assert.That(BurnRules.DamagePerSecond(10f, 9f, 1f), Is.EqualTo(10f));
        }
    }
}
