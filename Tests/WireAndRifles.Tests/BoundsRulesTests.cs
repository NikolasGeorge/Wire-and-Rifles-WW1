using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BoundsRulesTests
    {
        // A 10 x 10 square from the origin.
        private static readonly float[] SquareX = { 0f, 10f, 10f, 0f };
        private static readonly float[] SquareZ = { 0f, 0f, 10f, 10f };

        // An L: the square with its top-right quarter cut out.
        private static readonly float[] ShapeLX = { 0f, 10f, 10f, 5f, 5f, 0f };
        private static readonly float[] ShapeLZ = { 0f, 0f, 5f, 5f, 10f, 10f };

        [Test]
        public void InsideAndOutsideASquare()
        {
            Assert.That(BoundsRules.Inside(5f, 5f, SquareX, SquareZ), Is.True);
            Assert.That(BoundsRules.Inside(0.1f, 9.9f, SquareX, SquareZ), Is.True);
            Assert.That(BoundsRules.Inside(-0.1f, 5f, SquareX, SquareZ), Is.False);
            Assert.That(BoundsRules.Inside(5f, 10.1f, SquareX, SquareZ), Is.False);
            Assert.That(BoundsRules.Inside(50f, 50f, SquareX, SquareZ), Is.False);
        }

        [Test]
        public void TheCutOutCornerOfAnLIsOutside()
        {
            Assert.That(BoundsRules.Inside(2f, 8f, ShapeLX, ShapeLZ), Is.True);
            Assert.That(BoundsRules.Inside(8f, 2f, ShapeLX, ShapeLZ), Is.True);
            Assert.That(BoundsRules.Inside(8f, 8f, ShapeLX, ShapeLZ), Is.False);
        }

        [Test]
        public void NoOutlineMeansNoEdge()
        {
            Assert.That(BoundsRules.Inside(500f, -500f, new float[0], new float[0]), Is.True);
            Assert.That(BoundsRules.Inside(500f, -500f, null, null), Is.True);
            Assert.That(BoundsRules.Inside(500f, -500f, new[] { 0f, 1f }, new[] { 0f, 1f }), Is.True);
        }

        [Test]
        public void TheCountRunsOutsideAndStartsOverInside()
        {
            float t = BoundsRules.OutsideFor(0f, true, true, 0.5f);
            t = BoundsRules.OutsideFor(t, true, true, 0.5f);
            Assert.That(t, Is.EqualTo(1f).Within(0.0001f));

            Assert.That(BoundsRules.OutsideFor(t, false, true, 0.5f), Is.EqualTo(0f));
        }

        [Test]
        public void TheCountIsHeldWhileDowned()
        {
            Assert.That(BoundsRules.OutsideFor(4f, true, false, 0.5f), Is.EqualTo(4f));
            Assert.That(BoundsRules.OutsideFor(4f, false, false, 0.5f), Is.EqualTo(0f));
        }

        [Test]
        public void TheWarningCountsDownWholeSeconds()
        {
            Assert.That(BoundsRules.SecondsShown(0.01f, 10f), Is.EqualTo(10));
            Assert.That(BoundsRules.SecondsShown(9.2f, 10f), Is.EqualTo(1));
            Assert.That(BoundsRules.SecondsShown(10f, 10f), Is.EqualTo(0));
            Assert.That(BoundsRules.SecondsShown(12f, 10f), Is.EqualTo(0));
        }

        [Test]
        public void TheServerWaitsOutTheGrace()
        {
            Assert.That(BoundsRules.TimeUp(10f, 10f, 0.5f), Is.False);
            Assert.That(BoundsRules.TimeUp(10.5f, 10f, 0.5f), Is.True);
            Assert.That(BoundsRules.TimeUp(10f, 10f, -1f), Is.True);
        }
    }
}
