using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class SpawnSwoopRulesTests
    {
        [Test]
        public void StartsAtTheMapViewAndEndsInHisEyes()
        {
            Assert.That(SpawnSwoopRules.Height(0f, 220f), Is.EqualTo(220f).Within(1e-3));
            Assert.That(SpawnSwoopRules.Slide(0f), Is.EqualTo(0f));
            Assert.That(SpawnSwoopRules.Behind(0f, 220f), Is.EqualTo(0f));
            Assert.That(SpawnSwoopRules.Pitch(0f, 10f), Is.EqualTo(90f).Within(1e-4));
            Assert.That(SpawnSwoopRules.Yaw(0f, 0f, 180f), Is.EqualTo(0f).Within(1e-4));
            Assert.That(SpawnSwoopRules.MapFogShare(0f), Is.EqualTo(1f).Within(1e-4));

            Assert.That(SpawnSwoopRules.Height(1f, 220f), Is.EqualTo(0f).Within(1e-3));
            Assert.That(SpawnSwoopRules.Slide(1f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(SpawnSwoopRules.Behind(1f, 0f), Is.EqualTo(0f));
            Assert.That(SpawnSwoopRules.Pitch(1f, 10f), Is.EqualTo(10f).Within(1e-4));
            Assert.That(SpawnSwoopRules.Yaw(1f, 0f, 180f), Is.EqualTo(180f).Within(1e-4));
            Assert.That(SpawnSwoopRules.Settle(1f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(SpawnSwoopRules.MapFogShare(1f), Is.EqualTo(0f).Within(1e-4));
        }

        [Test]
        public void AlwaysFallsAndNeverGoesUnderHim()
        {
            float last = 220f;

            for (int i = 1; i <= 100; i++)
            {
                float height = SpawnSwoopRules.Height(i / 100f, 220f);
                Assert.That(height, Is.LessThan(last).And.GreaterThanOrEqualTo(0f));
                last = height;
            }

            // A map camera level with or under him must not break it.
            Assert.That(SpawnSwoopRules.Height(0.5f, -5f), Is.EqualTo(0f).Within(1e-3));
        }

        [Test]
        public void ComesDownOnTopOfHimNotThroughWhatStandsRound()
        {
            // Under house height it has all but stopped sliding across the
            // map (at most 330 m away): what is left is the step behind him.
            for (int i = 0; i <= 100; i++)
            {
                float t = i / 100f;

                if (SpawnSwoopRules.Height(t, 220f) < 9f)
                {
                    Assert.That((1f - SpawnSwoopRules.Slide(t)) * 330f, Is.LessThan(1f), "t " + t);
                }
            }
        }

        [Test]
        public void TurnsTheShortWayRound()
        {
            Assert.That(SpawnSwoopRules.Yaw(1f, 0f, 350f), Is.EqualTo(-10f).Within(1e-3));
            Assert.That(SpawnSwoopRules.Yaw(1f, 350f, 10f), Is.EqualTo(370f).Within(1e-3));
        }

        [Test]
        public void NearClipShrinksToThePlayersOwn()
        {
            Assert.That(SpawnSwoopRules.NearClip(200f, 0.1f), Is.EqualTo(5f).Within(1e-4));
            Assert.That(SpawnSwoopRules.NearClip(5f, 0.1f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(SpawnSwoopRules.NearClip(0f, 0.1f), Is.EqualTo(0.1f).Within(1e-4));
        }
    }
}
