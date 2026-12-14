using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class PositionHistoryTests
    {
        private const float Bottom = 0.2f;
        private const float Top = 1.8f;

        [Test]
        public void EmptyHistoryIsInfinitelyFar()
        {
            PositionHistory history = new PositionHistory(8);

            Assert.That(history.MinDistanceToBody(0, 10, 0, 1, 0, Bottom, Top), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void BodyAxisDistance()
        {
            // Beside the chest: horizontal distance only.
            Assert.That(PositionHistory.DistanceToBodyAxis(0, 0, 0, 0.5f, 1f, 0, Bottom, Top), Is.EqualTo(0.5f).Within(1e-5f));
            // Above the head: measured to the top of the axis.
            Assert.That(PositionHistory.DistanceToBodyAxis(0, 0, 0, 0, 2.8f, 0, Bottom, Top), Is.EqualTo(1f).Within(1e-5f));
            // Below the feet, on raised ground.
            Assert.That(PositionHistory.DistanceToBodyAxis(0, 5, 0, 0, 5f, 0, Bottom, Top), Is.EqualTo(0.2f).Within(1e-5f));
        }

        [Test]
        public void FindsWhereTheTargetWasDuringTheWindow()
        {
            PositionHistory history = new PositionHistory(16);

            // Running along +X at 5 m/s, sampled every 0.1 s.
            for (int i = 0; i <= 10; i++)
            {
                history.Add(i * 0.1, i * 0.5f, 0, 0);
            }

            // The shooter hit where the target was at t = 0.6 (x = 3).
            float recent = history.MinDistanceToBody(0.5, 1.0, 3f, 1f, 0, Bottom, Top);
            Assert.That(recent, Is.EqualTo(0f).Within(1e-5f));

            // The same impact checked only against the last 0.1 s is 2 m off.
            float now = history.MinDistanceToBody(0.9, 1.0, 3f, 1f, 0, Bottom, Top);
            Assert.That(now, Is.EqualTo(1.5f).Within(1e-5f));
        }

        [Test]
        public void IncludesThePositionInForceWhenTheWindowOpens()
        {
            PositionHistory history = new PositionHistory(8);
            history.Add(0.0, 0, 0, 0);
            history.Add(1.0, 10, 0, 0);

            // Window 0.5-0.9: the target was still at x = 0 (sampled at 0.0).
            Assert.That(history.MinDistanceToBody(0.5, 0.9, 0, 1, 0, Bottom, Top), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void IgnoresSamplesAfterTheWindow()
        {
            PositionHistory history = new PositionHistory(8);
            history.Add(0.0, 0, 0, 0);
            history.Add(1.0, 10, 0, 0);

            Assert.That(history.MinDistanceToBody(0.0, 0.5, 10, 1, 0, Bottom, Top), Is.EqualTo(10f).Within(1e-5f));
        }

        [Test]
        public void OldSamplesFallOffTheEnd()
        {
            PositionHistory history = new PositionHistory(4);

            for (int i = 0; i < 10; i++)
            {
                history.Add(i, i, 0, 0);
            }

            Assert.That(history.Count, Is.EqualTo(4));
            // x = 0 was overwritten; the oldest left is x = 6.
            Assert.That(history.MinDistanceToBody(-100, 100, 0, 1, 0, Bottom, Top), Is.EqualTo(6f).Within(1e-5f));
        }

        [Test]
        public void SameTimeReplacesTheNewestSample()
        {
            PositionHistory history = new PositionHistory(4);
            history.Add(1.0, 0, 0, 0);
            history.Add(1.0, 5, 0, 0);

            Assert.That(history.Count, Is.EqualTo(1));
            Assert.That(history.MinDistanceToBody(0, 2, 5, 1, 0, Bottom, Top), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void ClearForgetsEverything()
        {
            PositionHistory history = new PositionHistory(4);
            history.Add(1.0, 0, 0, 0);
            history.Clear();
            history.Add(0.5, 3, 0, 0);

            Assert.That(history.Count, Is.EqualTo(1));
            Assert.That(history.MinDistanceToBody(0, 2, 0, 1, 0, Bottom, Top), Is.EqualTo(3f).Within(1e-5f));
        }

        [Test]
        public void LookBackCoversPingAndInterpolation()
        {
            Assert.That(PositionHistory.LookBackSeconds(150, 0.1, 0.1, 1.0), Is.EqualTo(0.35).Within(1e-9));
            Assert.That(PositionHistory.LookBackSeconds(2000, 0.1, 0.1, 1.0), Is.EqualTo(1.0));
            Assert.That(PositionHistory.LookBackSeconds(0, 0.1, 0.1, 1.0), Is.EqualTo(1.0), "unknown ping");
        }

        [Test]
        public void CapacityCoversTheTime()
        {
            Assert.That(PositionHistory.CapacityFor(1.5, 1.0 / 30.0), Is.EqualTo(47));
            Assert.That(PositionHistory.CapacityFor(1.5, 0), Is.EqualTo(64));
        }
    }
}
