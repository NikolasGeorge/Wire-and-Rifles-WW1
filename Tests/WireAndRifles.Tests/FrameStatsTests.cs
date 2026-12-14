using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class FrameStatsTests
    {
        [Test]
        public void EmptyStatsAreZero()
        {
            FrameStats stats = new FrameStats();

            Assert.That(stats.AverageMs, Is.EqualTo(0f));
            Assert.That(stats.Percentile(0.95f), Is.EqualTo(0f));
            Assert.That(stats.MaxMs, Is.EqualTo(0f));
        }

        [Test]
        public void AverageMaxAndSlowFrames()
        {
            FrameStats stats = new FrameStats(50f);

            stats.Add(10f);
            stats.Add(20f);
            stats.Add(60f);

            Assert.That(stats.Count, Is.EqualTo(3));
            Assert.That(stats.AverageMs, Is.EqualTo(30f).Within(0.001f));
            Assert.That(stats.MaxMs, Is.EqualTo(60f));
            Assert.That(stats.SlowFrames, Is.EqualTo(1));
        }

        [Test]
        public void PercentileFindsTheSlowTail()
        {
            FrameStats stats = new FrameStats();

            for (int i = 0; i < 95; i++)
            {
                stats.Add(5f);
            }

            for (int i = 0; i < 5; i++)
            {
                stats.Add(40f);
            }

            Assert.That(stats.Percentile(0.95f), Is.EqualTo(5.5f).Within(0.001f));
            Assert.That(stats.Percentile(0.99f), Is.EqualTo(40f).Within(0.51f));
            Assert.That(stats.Percentile(1f), Is.EqualTo(40f).Within(0.51f));
        }

        [Test]
        public void HugeFramesLandInTheLastBucket()
        {
            FrameStats stats = new FrameStats();
            stats.Add(5000f);

            Assert.That(stats.MaxMs, Is.EqualTo(5000f));
            Assert.That(stats.Percentile(0.5f), Is.LessThanOrEqualTo(5000f));
        }

        [Test]
        public void BadSamplesAreIgnored()
        {
            FrameStats stats = new FrameStats();
            stats.Add(float.NaN);
            stats.Add(-1f);

            Assert.That(stats.Count, Is.EqualTo(0));
        }

        [Test]
        public void ResetClearsEverything()
        {
            FrameStats stats = new FrameStats();
            stats.Add(80f);
            stats.Reset();

            Assert.That(stats.Count, Is.EqualTo(0));
            Assert.That(stats.MaxMs, Is.EqualTo(0f));
            Assert.That(stats.SlowFrames, Is.EqualTo(0));
            Assert.That(stats.Percentile(0.95f), Is.EqualTo(0f));
        }

        [Test]
        public void DescribeReadsWell()
        {
            FrameStats stats = new FrameStats();
            stats.Add(10f);
            stats.Add(10f);

            string line = stats.Describe(32, 30f, 900, 30, 812L * 1024 * 1024);

            Assert.That(line, Does.StartWith("32 players | frame avg 10.0 ms"));
            Assert.That(line, Does.Contain("30.0 ticks/s (target 30)"));
            Assert.That(line, Does.EndWith("812 MB"));
            Assert.That(stats.Describe(1, 0f, 0, 30, 0), Does.StartWith("1 player |"));
        }

        [Test]
        public void DescribesTrafficPerSecondAndPerPlayer()
        {
            string line = FrameStats.DescribeTraffic(30 * 1024 * 120, 30 * 1024 * 12, 30f, 12);

            Assert.That(line, Is.EqualTo("out 120.0 KB/s (10.0 per player), in 12.0 KB/s"));
        }

        [Test]
        public void TrafficWithNoPlayersOrTimeIsSafe()
        {
            Assert.That(FrameStats.DescribeTraffic(2048, 1024, 2f, 0), Is.EqualTo("out 1.0 KB/s, in 0.5 KB/s"));
            Assert.That(FrameStats.DescribeTraffic(2048, 1024, 0f, 4), Is.EqualTo("out 0.0 KB/s (0.0 per player), in 0.0 KB/s"));
        }
    }
}
