using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class FeelRulesTests
    {
        private const float W = 26f, Z = FeelRules.KickDamping;

        [Test]
        public void ASpringSwingsOutAsFarAsItIsPushedAndComesToRest()
        {
            var spring = new Spring();
            spring.Push(1f, W, Z);
            float most = 0f, least = 0f, mostAt = 0f;

            for (int i = 1; i <= 1000; i++)
            {
                spring.Step(0.001f, W, Z);
                if (spring.at > most) { most = spring.at; mostAt = i * 0.001f; }
                if (spring.at < least) least = spring.at;
            }

            Assert.That(most, Is.EqualTo(1f).Within(0.01f));
            Assert.That(mostAt, Is.LessThan(0.06f), "the kick is there at once");
            Assert.That(least, Is.InRange(-0.15f, -0.03f), "a small bounce, not a wobble");
            Assert.That(spring.at, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void ItMovesTheSameAtAnyFrameRate()
        {
            Spring slow = new Spring(), fast = new Spring();
            slow.Push(1f, W, Z);
            fast.Push(1f, W, Z);
            for (int i = 0; i < 3; i++) slow.Step(1f / 30f, W, Z, 0.2f);
            for (int i = 0; i < 24; i++) fast.Step(1f / 240f, W, Z, 0.2f);
            Assert.That(slow.at, Is.EqualTo(fast.at).Within(0.001f));
            Assert.That(slow.speed, Is.EqualTo(fast.speed).Within(0.02f));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        [TestCase(300)]
        public void TheWholeKickArrivesAndSoon(int framesPerSecond)
        {
            float left = 1f, come = 0f, dt = 1f / framesPerSecond;

            for (float t = 0f; t < 0.12f; t += dt)
            {
                float now = FeelRules.KickNow(left, dt);
                left -= now;
                come += now;
            }

            Assert.That(come, Is.EqualTo(1f).Within(0.005f), "as much in all as the gun kicks");
        }

        [Test]
        public void TheViewComesAllTheWayDownAgain()
        {
            float owed = 1f, since = 0f, dt = 1f / 60f;

            while (owed > 0f && since < 3f)
            {
                since += dt;
                float step = FeelRules.SettleNow(owed, 5f, since, dt);
                Assert.That(step, Is.GreaterThan(0f));
                owed -= step;
            }

            Assert.That(owed, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(since, Is.LessThan(0.6f));
        }

        [Test]
        public void TheGunGoesUpWithoutAJerkAndArrives()
        {
            Assert.That(FeelRules.Raise(0f), Is.EqualTo(0f));
            Assert.That(FeelRules.Raise(1f), Is.EqualTo(1f).Within(0.0001f));
            Assert.That(FeelRules.Raise(0.05f), Is.LessThan(0.05f));
            Assert.That(1f - FeelRules.Raise(0.95f), Is.LessThan(0.02f));

            for (float t = 0f; t < 1f; t += 0.05f)
            {
                Assert.That(FeelRules.Raise(t + 0.05f), Is.GreaterThan(FeelRules.Raise(t)));
            }
        }

        [Test]
        public void TheSightsAreUpWhenTheAimIsSteady()
        {
            Assert.That(FeelRules.AimSeconds(0.35f, false), Is.EqualTo(0.35f));
            Assert.That(FeelRules.AimSeconds(0.05f, false), Is.EqualTo(FeelRules.QuickestAim));
            Assert.That(FeelRules.AimSeconds(0.35f, true), Is.EqualTo(FeelRules.ScopeSeconds));
        }

        [Test]
        public void ThroughTheScopeItComesToRestOnItsOwnZoom()
        {
            Assert.That(FeelRules.ScopeView(3f, 0f), Is.LessThan(3f * 1.4f), "or ScopeView would not show it");
            Assert.That(FeelRules.ScopeView(3f, 1f), Is.EqualTo(3f).Within(0.001f));
        }

        [Test]
        public void AKerbIsNothingAndAFallIsNotTooMuch()
        {
            Assert.That(FeelRules.Landing(2f), Is.EqualTo(0f));
            Assert.That(FeelRules.Landing(4.6f), Is.InRange(0.04f, 0.08f));
            Assert.That(FeelRules.Landing(60f), Is.EqualTo(0.15f));
            Assert.That(FeelRules.LandingNod(60f), Is.EqualTo(3f));
        }

        [Test]
        public void StepsAreHeavierAtARunAndNothingThroughAScope()
        {
            Assert.That(FeelRules.Footfall(6f, true), Is.GreaterThan(FeelRules.Footfall(3.5f, false) * 2f));
            Assert.That(FeelRules.HeadShare(80f, 80f), Is.EqualTo(1f));
            Assert.That(FeelRules.HeadShare(3f, 80f), Is.LessThan(0.01f));
        }
    }
}
